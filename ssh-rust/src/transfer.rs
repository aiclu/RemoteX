/// JSON representation of one remote item, mirroring `RemoteItem` in C#.
#[derive(serde::Serialize)]
pub struct RemoteItemDto {
    pub name: String,
    pub full_name: String,
    pub is_directory: bool,
    pub is_symlink: bool,
    pub size: u64,
    /// Unix epoch seconds, 0 if unknown.
    pub last_update: i64,
}

/// Called by either protocol with the total number of bytes transferred.
pub type ProgressCb = extern "C" fn(u64);

// A null or undersized output buffer is a size query, never a partial read.
pub unsafe fn list_directory(
    list: fn(i64, &str) -> Result<String, String>,
    handle: i64,
    path: *const std::ffi::c_char,
    out_buf: *mut u8,
    out_cap: usize,
    out_len: *mut usize,
    err_buf: *mut std::ffi::c_char,
    err_cap: usize,
) -> i32 {
    use crate::{cstr_to_owned, guard, write_err, SR_ERR_CONNECT, SR_ERR_INVALID_ARG, SR_OK};
    guard(|| {
        if out_len.is_null() {
            unsafe { write_err(err_buf, err_cap, "null output length") };
            return SR_ERR_INVALID_ARG;
        }
        unsafe { *out_len = 0 };
        let Some(path) = (unsafe { cstr_to_owned(path) }) else {
            unsafe { write_err(err_buf, err_cap, "null path") };
            return SR_ERR_INVALID_ARG;
        };
        match list(handle, &path) {
            Ok(json) => {
                unsafe {
                    *out_len = json.len();
                    if !out_buf.is_null() && json.len() <= out_cap {
                        std::ptr::copy_nonoverlapping(json.as_ptr(), out_buf, json.len());
                    }
                }
                SR_OK
            }
            Err(e) => {
                unsafe { write_err(err_buf, err_cap, &e) };
                SR_ERR_CONNECT
            }
        }
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::{SR_ERR_INVALID_ARG, SR_OK};
    use std::ptr::null_mut;

    #[test]
    fn directory_size_query_and_exact_copy_are_byte_based() {
        const JSON: &str = r#"[{"name":"文件"}]"#;
        let mut buffer = vec![0xff; JSON.len()];
        let mut len = 0;
        let read = |ptr, cap, written| unsafe {
            list_directory(
                |_, _| Ok(JSON.to_owned()),
                1,
                c"/".as_ptr(),
                ptr,
                cap,
                written,
                null_mut(),
                0,
            )
        };
        assert_eq!(read(null_mut(), 0, null_mut()), SR_ERR_INVALID_ARG);
        assert_eq!(read(null_mut(), 0, &mut len), SR_OK);
        assert_eq!(len, JSON.len());
        assert_eq!(read(buffer.as_mut_ptr(), len - 1, &mut len), SR_OK);
        assert_eq!(len, JSON.len());
        assert!(buffer.iter().all(|b| *b == 0xff));
        assert_eq!(read(buffer.as_mut_ptr(), len, &mut len), SR_OK);
        assert_eq!(buffer, JSON.as_bytes());
    }
}
