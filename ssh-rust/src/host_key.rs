use russh::client::{self, Handle};
use russh::keys::{HashAlg, PublicKey};
use std::sync::Arc;
use std::time::Duration;
use tokio::sync::oneshot;

/// The fingerprint is borrowed for this call only. Only an explicit 1 accepts it.
pub type VerifyFn = extern "C" fn(*const u8, usize) -> i32;

type KeyRequest = (PublicKey, oneshot::Sender<bool>);

pub struct Handler {
    request: Option<oneshot::Sender<KeyRequest>>,
    trusted: Option<PublicKey>,
}

impl client::Handler for Handler {
    type Error = russh::Error;

    async fn check_server_key(&mut self, key: &PublicKey) -> Result<bool, Self::Error> {
        let Some(request) = self.request.take() else {
            return Ok(self.trusted.as_ref() == Some(key));
        };
        let (answer, result) = oneshot::channel();
        if request.send((key.clone(), answer)).is_err() {
            return Ok(false);
        }
        let accepted = result.await.unwrap_or(false);
        if accepted {
            self.trusted = Some(key.clone());
        }
        Ok(accepted)
    }
}

/// Keep the borrowed .NET delegate on the blocking connect caller. russh runs
/// the handler on a separate task that can outlive a cancelled handshake.
pub(crate) async fn connect(
    config: Arc<client::Config>,
    host: &str,
    port: u16,
    timeout: Duration,
    verify: Option<VerifyFn>,
) -> Result<Handle<Handler>, String> {
    let (request, mut incoming) = oneshot::channel();
    let handler = Handler {
        request: Some(request),
        trusted: None,
    };
    let handshake = client::connect(config, (host, port), handler);
    tokio::pin!(handshake);
    let timed_out = || {
        format!(
            "connection to {host}:{port} timed out after {}s",
            timeout.as_secs()
        )
    };
    let (key, answer) = tokio::select! {
        event = &mut incoming => match event {
            Ok(request) => request,
            Err(_) => return Err(match tokio::time::timeout(timeout, handshake).await.map_err(|_| timed_out())? {
                Err(error) => error.to_string(),
                Ok(_) => "SSH server key missing".into(),
            }),
        },
        result = &mut handshake => return Err(match result {
            Err(error) => error.to_string(),
            Ok(_) => "SSH server key missing".into(),
        }),
        _ = tokio::time::sleep(timeout) => return Err(timed_out()),
    };

    let accepted = if let Some(callback) = verify {
        let fingerprint = key.fingerprint(HashAlg::Sha256).to_string();
        callback(fingerprint.as_ptr(), fingerprint.len()) == 1
    } else {
        // Legacy native clients have no confirmation UI. Only accept a key
        // already present in the user's OpenSSH known_hosts, never add one.
        #[cfg(windows)]
        let recorded = std::env::var_os("USERPROFILE").and_then(|home| {
            let file = std::path::PathBuf::from(home)
                .join(".ssh")
                .join("known_hosts");
            russh::keys::check_known_hosts_path(host, port, &key, file).ok()
        });
        #[cfg(not(windows))]
        let recorded = russh::keys::check_known_hosts(host, port, &key).ok();
        recorded == Some(true)
    };
    if !accepted {
        let _ = answer.send(false);
        return Err("SSH host key not trusted".into());
    }
    answer.send(true).map_err(|_| "SSH handshake closed")?;
    // User confirmation does not consume the network deadline.
    tokio::time::timeout(timeout, handshake)
        .await
        .map_err(|_| timed_out())?
        .map_err(|e| e.to_string())
}

#[cfg(test)]
pub(crate) fn fixture(expected: PublicKey) -> Handler {
    let (request, incoming) = oneshot::channel::<KeyRequest>();
    tokio::spawn(async move {
        if let Ok((key, answer)) = incoming.await {
            let _ = answer.send(key == expected);
        }
    });
    Handler {
        request: Some(request),
        trusted: None,
    }
}
