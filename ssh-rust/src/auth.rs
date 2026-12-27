use russh::client::{AuthResult, Handle, KeyboardInteractiveAuthResponse as Challenge};
use russh::MethodKind;
use std::sync::Arc;
use std::time::Duration;

// Synchronous callback scoped to one connect call. UTF-8 buffers are borrowed
// only until return. Returns the number of bytes written, or -1 on cancellation.
pub type PromptFn = extern "C" fn(*const u8, usize, *mut u8, usize) -> i32;

fn ask(callback: Option<PromptFn>, instructions: &str, prompt: &str) -> Result<String, String> {
    let callback = callback.ok_or("interactive authentication requires user input")?;
    let message = format!("{}\n{}", instructions.trim(), prompt.trim());
    if message.len() > 4096 {
        return Err("SSH challenge is too long".into());
    }
    let mut buffer = [0u8; 4096];
    let written = callback(
        message.as_ptr(),
        message.len(),
        buffer.as_mut_ptr(),
        buffer.len(),
    );
    let result = buffer
        .get(..written as usize)
        .ok_or("interactive authentication cancelled".to_string())
        .and_then(|bytes| String::from_utf8(bytes.to_vec()).map_err(|_| "invalid response".into()));
    buffer.fill(0);
    result
}

fn is_password(prompt: &str, echo: bool) -> bool {
    let label = prompt.trim().trim_end_matches([':', '：']).trim_end();
    !echo && (label.eq_ignore_ascii_case("password") || label == "密码" || label == "密碼")
}

pub async fn authenticate(
    session: &mut Handle<crate::Handler>,
    user: &str,
    password: Option<&str>,
    key_path: Option<&str>,
    callback: Option<PromptFn>,
) -> Result<(), String> {
    // Each network exchange gets its own deadline. Time spent in the synchronous
    // user prompt must not consume the network timeout or trigger SFTP retries.
    async fn exchange<T>(
        request: impl std::future::Future<Output = Result<T, russh::Error>>,
    ) -> Result<T, russh::Error> {
        tokio::time::timeout(Duration::from_secs(45), request)
            .await
            .map_err(|_| russh::Error::ConnectionTimeout)?
    }
    let transport = |e: russh::Error| format!("SSH authentication: {e}");
    let remaining = match (password, key_path) {
        (Some(_), Some(_)) => return Err("password and private key are mutually exclusive".into()),
        (None, Some(path)) => {
            let key = russh::keys::load_secret_key(path, None)
                .map_err(|e| format!("cannot load private key: {e}"))?;
            let hash = exchange(session.best_supported_rsa_hash())
                .await
                .map_err(transport)?
                .flatten();
            let key = russh::keys::PrivateKeyWithHashAlg::new(Arc::new(key), hash);
            match exchange(session.authenticate_publickey(user, key))
                .await
                .map_err(transport)?
            {
                AuthResult::Success => return Ok(()),
                AuthResult::Failure { remaining_methods } => remaining_methods,
            }
        }
        (pw, None) => {
            // Discover methods before sending a secret. Some servers advertise only
            // publickey and keyboard-interactive and reject a password request.
            let methods = match exchange(session.authenticate_none(user))
                .await
                .map_err(transport)?
            {
                AuthResult::Success => return Ok(()),
                AuthResult::Failure { remaining_methods } => remaining_methods,
            };
            if let Some(pw) = pw.filter(|_| methods.contains(&MethodKind::Password)) {
                match exchange(session.authenticate_password(user, pw))
                    .await
                    .map_err(transport)?
                {
                    AuthResult::Success => return Ok(()),
                    AuthResult::Failure { remaining_methods } => remaining_methods,
                }
            } else {
                if pw.is_some() && !methods.contains(&MethodKind::KeyboardInteractive) {
                    return Err(
                        "server did not offer password or keyboard-interactive authentication"
                            .into(),
                    );
                }
                methods
            }
        }
    };
    if !remaining.contains(&MethodKind::KeyboardInteractive) {
        return Err(match (password, key_path) {
            (_, Some(_)) => "SSH private key rejected",
            (Some(_), _) => "SSH password authentication rejected",
            _ => "no SSH credentials provided",
        }
        .into());
    }

    let mut reply = exchange(session.authenticate_keyboard_interactive_start(user, None))
        .await
        .map_err(transport)?;
    let mut saved = password;
    let mut stage = "before any prompt";
    let mut rounds = 0;
    let mut budget = 16;
    loop {
        match reply {
            Challenge::Success => return Ok(()),
            Challenge::Failure { .. } => {
                return Err(format!(
                    "SSH keyboard-interactive authentication rejected ({stage})"
                ));
            }
            Challenge::InfoRequest {
                instructions,
                prompts,
                ..
            } => {
                rounds += 1;
                let answers = (|| {
                    if rounds > 8 || prompts.len() > budget {
                        return Err("too many SSH authentication challenges".to_string());
                    }
                    budget -= prompts.len();
                    let mut answers = Vec::with_capacity(prompts.len());
                    for prompt in prompts {
                        if is_password(&prompt.prompt, prompt.echo) {
                            if let Some(pw) = saved.take() {
                                stage = "after automatic password response";
                                answers.push(pw.to_owned());
                                continue;
                            }
                        }
                        stage = "after interactive input";
                        answers.push(ask(callback, &instructions, &prompt.prompt)?);
                    }
                    Ok(answers)
                })();
                let answers = match answers {
                    Ok(values) => values,
                    Err(error) => {
                        // russh 0.50 waits for an AuthInfoResponse before it can
                        // process disconnect. Abort with zero answers, never a partial secret.
                        let _ = tokio::time::timeout(
                            Duration::from_millis(250),
                            session.authenticate_keyboard_interactive_respond(Vec::new()),
                        )
                        .await;
                        return Err(error);
                    }
                };
                reply = exchange(session.authenticate_keyboard_interactive_respond(answers))
                    .await
                    .map_err(transport)?;
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use russh::server::{self, Auth};
    use std::borrow::Cow;

    #[test]
    fn only_exact_hidden_password_prompts_use_saved_secret() {
        assert!(is_password(" Password: ", false));
        assert!(is_password("密码：", false));
        assert!(!is_password("Password:", true));
        for p in [
            "One-time password:",
            "New password:",
            "OTP:",
            "",
            "Password + token:",
        ] {
            assert!(!is_password(p, false));
        }
    }

    struct MockServer(u8);
    impl server::Handler for MockServer {
        type Error = russh::Error;
        async fn auth_none(&mut self, user: &str) -> Result<Auth, Self::Error> {
            let mut methods = russh::MethodSet::empty();
            methods.push(MethodKind::PublicKey);
            if user != "interactive-only" && user != "early-reject" {
                methods.push(MethodKind::Password);
            }
            methods.push(MethodKind::KeyboardInteractive);
            Ok(Auth::Reject {
                proceed_with_methods: Some(methods),
            })
        }
        async fn channel_open_session(
            &mut self,
            _: russh::Channel<server::Msg>,
            _: &mut server::Session,
        ) -> Result<bool, Self::Error> {
            Ok(true)
        }
        async fn subsystem_request(
            &mut self,
            id: russh::ChannelId,
            name: &str,
            session: &mut server::Session,
        ) -> Result<(), Self::Error> {
            assert_eq!(name, "sftp");
            session.channel_success(id)
        }
        async fn data(
            &mut self,
            id: russh::ChannelId,
            bytes: &[u8],
            session: &mut server::Session,
        ) -> Result<(), Self::Error> {
            // Minimal SFTP v3 handshake. No file access.
            if bytes.get(4) == Some(&1) {
                session.data(
                    id,
                    russh::CryptoVec::from_slice(&[0, 0, 0, 5, 2, 0, 0, 0, 3]),
                )?;
            }
            Ok(())
        }
        async fn auth_password(&mut self, user: &str, pw: &str) -> Result<Auth, Self::Error> {
            if user == "interactive-only" {
                // Simulate a server that refuses any further auth after an unsupported method.
                self.0 = 99;
            }
            if pw == "standard" {
                return Ok(Auth::Accept);
            }
            let mut methods = russh::MethodSet::empty();
            methods.push(MethodKind::PublicKey);
            if pw != "key-only" {
                methods.push(MethodKind::KeyboardInteractive);
            }
            Ok(Auth::Reject {
                proceed_with_methods: Some(methods),
            })
        }

        async fn auth_keyboard_interactive<'a>(
            &'a mut self,
            user: &str,
            _: &str,
            response: Option<server::Response<'a>>,
        ) -> Result<Auth, Self::Error> {
            if user == "early-reject" {
                return Ok(Auth::Reject {
                    proceed_with_methods: None,
                });
            }
            let answer = response.and_then(|mut r| r.next());
            let prompt = match (self.0, answer.as_deref()) {
                (0, None) => "Password: ",
                (1, Some(b"saved")) if user == "single" || user == "interactive-only" => {
                    return Ok(Auth::Accept)
                }
                (1, Some(b"saved")) => "Verification code:",
                (2, Some(b"123456")) => return Ok(Auth::Accept),
                _ => {
                    return Ok(Auth::Reject {
                        proceed_with_methods: None,
                    })
                }
            };
            self.0 += 1;
            Ok(Auth::Partial {
                name: "test".into(),
                instructions: "".into(),
                prompts: Cow::Owned(vec![(prompt.into(), false)]),
            })
        }
    }

    extern "C" fn otp(msg: *const u8, n: usize, out: *mut u8, cap: usize) -> i32 {
        if unsafe { std::slice::from_raw_parts(msg, n) } != b"\nVerification code:" || cap < 6 {
            return -1;
        }
        unsafe { std::ptr::copy_nonoverlapping(b"123456".as_ptr(), out, 6) };
        6
    }
    extern "C" fn cancel(_: *const u8, _: usize, _: *mut u8, _: usize) -> i32 {
        -1
    }

    fn config() -> server::Config {
        server::Config {
            auth_rejection_time: Duration::ZERO,
            keys: vec![russh::keys::PrivateKey::random(
                &mut rand::rngs::OsRng,
                russh::keys::Algorithm::Ed25519,
            )
            .unwrap()],
            ..Default::default()
        }
    }

    #[tokio::test]
    async fn loopback_ssh_and_sftp_entry_points() {
        for (sftp, allow) in [(false, true), (true, true), (false, false), (true, false)] {
            let listener = tokio::net::TcpListener::bind("127.0.0.1:0").await.unwrap();
            let port = listener.local_addr().unwrap().port();
            let server = tokio::spawn(async move {
                let (socket, _) = listener.accept().await.unwrap();
                let session = server::run_stream(Arc::new(config()), socket, MockServer(0))
                    .await
                    .unwrap();
                let _ = session.await;
            });
            tokio::task::spawn_blocking(move || unsafe {
                let connect = if sftp {
                    crate::sr_sftp_connect_verified
                } else {
                    crate::sr_connect_verified
                };
                let mut handle = 0;
                let mut error = [0i8; 512];
                let rc = connect(
                    c"127.0.0.1".as_ptr(),
                    port,
                    c"mfa".as_ptr(),
                    c"saved".as_ptr(),
                    std::ptr::null(),
                    &mut handle,
                    error.as_mut_ptr(),
                    error.len(),
                    Some(otp),
                    Some(if allow { accept_test_key } else { reject_test_key }),
                );
                if !allow {
                    assert_eq!(rc, crate::SR_ERR_CONNECT);
                    assert_eq!(handle, 0);
                    let message = std::ffi::CStr::from_ptr(error.as_ptr()).to_string_lossy();
                    assert!(message.contains("not trusted"), "{message}");
                    return;
                }
                assert_eq!(
                    rc,
                    crate::SR_OK,
                    "{:?}",
                    std::ffi::CStr::from_ptr(error.as_ptr())
                );
                assert_ne!(handle, 0);
                if sftp {
                    crate::sr_sftp_disconnect(handle);
                } else {
                    crate::sr_disconnect(handle);
                }
            })
            .await
            .unwrap();
            server.abort();
        }
    }

    extern "C" fn reject_test_key(_: *const u8, _: usize) -> i32 {
        0
    }

    extern "C" fn accept_test_key(ptr: *const u8, len: usize) -> i32 {
        let fingerprint = unsafe { std::slice::from_raw_parts(ptr, len) };
        i32::from(fingerprint.starts_with(b"SHA256:") && len == 50)
    }

    async fn login(user: &str, password: &str, cb: Option<PromptFn>) -> Result<(), String> {
        let (client, server) = tokio::io::duplex(65536);
        let config = config();
        let handler = crate::host_key::fixture(config.keys[0].public_key().clone());
        tokio::spawn(async move {
            let session = server::run_stream(Arc::new(config), server, MockServer(0))
                .await
                .unwrap();
            let _ = session.await;
        });
        let mut handle = russh::client::connect_stream(Default::default(), client, handler)
            .await
            .unwrap();
        tokio::time::timeout(
            Duration::from_secs(4),
            authenticate(&mut handle, user, Some(password), None, cb),
        )
        .await
        .unwrap()
    }

    #[tokio::test]
    async fn respects_interactive_only_method_list() {
        login("interactive-only", "saved", None).await.unwrap();
    }

    #[tokio::test]
    async fn in_memory_password_and_interactive() {
        login("single", "standard", None).await.unwrap();
        login("single", "saved", None).await.unwrap();
        login("mfa", "saved", Some(otp)).await.unwrap();
    }

    #[tokio::test]
    async fn in_memory_rejection_and_cancellation() {
        assert!(login("early-reject", "saved", None)
            .await
            .unwrap_err()
            .contains("before any prompt"));
        assert!(login("single", "key-only", Some(otp))
            .await
            .unwrap_err()
            .contains("password authentication rejected"));
        assert!(login("single", "incorrect", None)
            .await
            .unwrap_err()
            .contains("after automatic password response"));
        assert!(login("mfa", "saved", Some(cancel))
            .await
            .unwrap_err()
            .contains("cancelled"));
    }
}
