using System;
using System.Runtime.InteropServices;

namespace _1RM.Service.RustSsh
{
    /// <summary>
    /// P/Invoke declarations for the Rust SSH core (<c>ssh_rust.dll</c>, a cdylib).
    ///
    /// FFI contract mirrored from <c>ssh-rust/src/lib.rs</c>. Keep the two sides
    /// in sync when either changes.
    /// </summary>
    internal static partial class SshRustNative
    {
        /// <summary>
        /// Allocate a new session handle.
        /// </summary>
        [LibraryImport(DllName, StringMarshalling = StringMarshalling.Utf8)]
        internal static partial int sr_connect_verified(
            string host,
            ushort port,
            string user,
            string? password,
            string? keyPath,
            out long handle,
            [Out] byte[] errBuf,
            nuint errCap,
            SshChallenge.Callback prompt,
            SshHostTrust.Callback verify);

        /// <summary>
        /// Allocate a new telnet session handle (raw TCP with minimal IAC negotiation).
        /// </summary>
        [LibraryImport(DllName, StringMarshalling = StringMarshalling.Utf8)]
        internal static partial int sr_connect_telnet(
            string host,
            ushort port,
            out long handle,
            [Out] byte[] errBuf,
            nuint errCap);

        /// <summary>
        /// Allocate a new serial port session handle. Parity/stop bits/flow control
        /// are encoded as integers by the caller (see <c>Serial.cs</c>).
        /// </summary>
        [LibraryImport(DllName, StringMarshalling = StringMarshalling.Utf8)]
        internal static partial int sr_connect_serial(
            string portName,
            uint baudRate,
            byte dataBits,
            byte parity,
            byte stopBits,
            byte flowControl,
            out long handle,
            [Out] byte[] errBuf,
            nuint errCap);

        /// <summary>
        /// Notify the remote PTY of a resize.
        /// </summary>
        [LibraryImport(DllName)]
        internal static partial int sr_resize(long handle, uint cols, uint rows);

        /// <summary>
        /// Register the Rust -> C# log callback. Must be called once at startup
        /// so Rust session logs flow into <see cref="SimpleLogHelper"/>.
        /// </summary>
        [LibraryImport(DllName)]
        internal static partial int sr_set_log_callback(LogCallback? cb);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void LogCallback(int level, IntPtr msgPtr);
    }
}
