using System.Runtime.InteropServices;

namespace _1RM.Service.RustSsh;

// Also compiled by ffi-smoke-test. Rust usize and *mut usize require native-sized lengths.
internal static partial class SshRustNative
{
    internal const string DllName = "ssh_rust";

    internal const int SR_OK = 0;
    internal const int SR_ERR_INVALID_HANDLE = -1;
    internal const int SR_ERR_PANIC = -2;
    internal const int SR_ERR_INVALID_ARG = -3;
    internal const int SR_ERR_CONNECT = -4;
    internal const int SR_ERR_CLOSED = -5;
    internal const int SR_ERR_NO_DATA = 1;

    [LibraryImport(DllName)]
    internal static partial int sr_write(long handle, [In] byte[] data, nuint len);

    [LibraryImport(DllName)]
    internal static partial int sr_poll_read(long handle, [Out] byte[] buf, nuint cap, out nuint outLen);

    [LibraryImport(DllName)]
    internal static partial int sr_disconnect(long handle);
}
