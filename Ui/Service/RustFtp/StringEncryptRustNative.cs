using System;
using System.Runtime.InteropServices;
using System.Text;

namespace _1RM.Service.RustFtp
{
    /// <summary>
    /// P/Invoke declarations for the string-encryption FFI exported by the
    /// in-process Rust core (`ssh_rust.dll`). Re-implements the algorithms of
    /// the `1Remote.Security` package so existing stored passwords keep working
    /// (see docs/adr/0009). UTF-8 marshalling for all string parameters.
    /// </summary>
    internal static partial class StringEncryptRustNative
    {
        public const int SR_OK = 0;
        public const int SR_ERR_INVALID_ARG = -3;
        public const int SR_ERR_CONNECT = -4;

        [LibraryImport("ssh_rust", StringMarshalling = StringMarshalling.Utf8)]
        internal static partial int sr_string_encrypt(
            string plain,
            string salt,
            string? secondaryKey,
            IntPtr outBuf,
            nint outCap,
            out nint outLen,
            IntPtr errBuf,
            nint errCap);

        [LibraryImport("ssh_rust", StringMarshalling = StringMarshalling.Utf8)]
        internal static partial int sr_string_decrypt(
            string cipher,
            string salt,
            string? secondaryKey,
            IntPtr outBuf,
            nint outCap,
            out nint outLen,
            IntPtr errBuf,
            nint errCap);
    }

    /// <summary>
    /// Managed wrapper over the Rust string-encryption FFI. Exposes the same
    /// shape as the old `1Remote.Security` usage so callers don't change.
    /// Thread-safe for independent calls; salt is passed per call.
    /// </summary>
    internal static class RustStringEncipher
    {
        /// <summary>Encrypt via the Rust core.</summary>
        public static string Encrypt(string plain, string salt)
        {
            return EncryptWithKey(plain, salt, null);
        }

        /// <summary>Encrypt with an optional secondary key (matches 1Remote.Security).</summary>
        public static string EncryptWithKey(string plain, string salt, string? secondaryKey)
        {
            var result = ReadResult((IntPtr buffer, int capacity, out nint length) =>
                StringEncryptRustNative.sr_string_encrypt(plain, salt, secondaryKey,
                    buffer, capacity, out length, IntPtr.Zero, 0));
            return !string.IsNullOrEmpty(result) ? result
                : throw new InvalidOperationException("Native credential encryption failed.");
        }

        public static string? Decrypt(string cipher, string salt)
        {
            return DecryptWithKey(cipher, salt, null);
        }

        public static string? DecryptWithKey(string cipher, string salt, string? secondaryKey)
        {
            return ReadResult((IntPtr buffer, int capacity, out nint length) =>
                StringEncryptRustNative.sr_string_decrypt(cipher, salt, secondaryKey,
                    buffer, capacity, out length, IntPtr.Zero, 0));
        }

        internal delegate int WriteResult(IntPtr buffer, int capacity, out nint length);

        internal static unsafe string? ReadResult(WriteResult write)
        {
            // SR_OK can mean size only. Each call encrypts again, so the timestamp
            // suffix can change the required length between probing and writing.
            var capacity = 0;
            for (var attempt = 0; attempt < 4; attempt++)
            {
                var buffer = new byte[capacity];
                try
                {
                    fixed (byte* ptr = buffer)
                    {
                        var rc = write((IntPtr)ptr, capacity, out var length);
                        if (rc != StringEncryptRustNative.SR_OK)
                            return null;
                        if (length < 0 || length > Array.MaxLength)
                            throw new InvalidOperationException("Invalid native credential result length.");
                        if (length <= capacity)
                            return Encoding.UTF8.GetString(buffer, 0, (int)length);
                        capacity = (int)length;
                    }
                }
                finally
                {
                    System.Security.Cryptography.CryptographicOperations.ZeroMemory(buffer);
                }
            }
            throw new InvalidOperationException("Native credential result exceeded the buffer repeatedly.");
        }
    }
}
