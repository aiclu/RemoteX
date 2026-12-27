using System;
using System.Runtime.InteropServices;
using System.Text;
using _1RM.Service.RustSsh;

// Offline by default. Set LIVE_HOST to opt into the separate live connection check.
internal static partial class Program
{
    // The non-interactive entry point also lets us exercise a null output pointer.
    [LibraryImport(SshRustNative.DllName, StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial int sr_connect(
        string host, ushort port, string user, string? password, string? keyPath,
        long* handle, [Out] byte[] errBuf, nuint errCap);

    private static int _failures;

    private static int Main()
    {
        Console.WriteLine("== ssh-rust FFI smoke test ==");
        Console.WriteLine($"Is64BitProcess = {Environment.Is64BitProcess}");

        // Part 1: contract tests (no live server needed).
        Test("invalid handle returns error", InvalidHandle);
        Test("null handle_out rejected", NullHandleOut);
        Test("empty write succeeds", EmptyWrite);

        // Part 2: live connection (optional).
        var host = Environment.GetEnvironmentVariable("LIVE_HOST");
        if (!string.IsNullOrEmpty(host))
        {
            Test("live connect + read banner", () => LiveConnect(host));
        }
        else
        {
            Console.WriteLine("  [SKIP] live connect (set LIVE_HOST to enable)");
        }

        Console.WriteLine();
        if (_failures == 0)
        {
            Console.WriteLine("ALL CHECKS PASSED");
            return 0;
        }
        Console.WriteLine($"{_failures} CHECK(S) FAILED");
        return 1;
    }

    private static void Test(string name, Action body)
    {
        try
        {
            body();
            Console.WriteLine($"  [PASS] {name}");
        }
        catch (Exception e)
        {
            _failures++;
            Console.WriteLine($"  [FAIL] {name}: {e.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void InvalidHandle()
    {
        var buffer = new byte[8];
        var rc = SshRustNative.sr_poll_read(-999, buffer, (nuint)buffer.Length, out nuint length);
        Assert(rc == SshRustNative.SR_ERR_INVALID_HANDLE,
            $"invalid handle rc={rc} (want {SshRustNative.SR_ERR_INVALID_HANDLE})");
        Assert(length == 0, $"invalid handle returned {length} bytes");
    }

    private static unsafe void NullHandleOut()
    {
        var error = new byte[64];
        var rc = sr_connect("127.0.0.1", 0, "test", null, null, null, error, (nuint)error.Length);
        Assert(rc == SshRustNative.SR_ERR_INVALID_ARG, $"null handle_out rc={rc}");
        Assert(Encoding.UTF8.GetString(error).TrimEnd('\0') == "null handle_out", "wrong argument rejected");
    }

    private static void EmptyWrite()
    {
        // Rust treats zero bytes as a no-op before it looks up the session.
        var rc = SshRustNative.sr_write(-999, Array.Empty<byte>(), 0);
        Assert(rc == SshRustNative.SR_OK, $"empty write rc={rc}");
        rc = SshRustNative.sr_write(-999, new byte[1], 1);
        Assert(rc == SshRustNative.SR_ERR_INVALID_HANDLE, $"nonempty write rc={rc}");
    }

    private static unsafe void LiveConnect(string host)
    {
        var port = ushort.Parse(Environment.GetEnvironmentVariable("LIVE_PORT") ?? "22");
        var user = Environment.GetEnvironmentVariable("LIVE_USER") ?? "demo";
        var pass = Environment.GetEnvironmentVariable("LIVE_PASS") ?? "password";

        long handle = 0;
        var error = new byte[1024];
        var rc = sr_connect(host, port, user, pass, null, &handle, error, (nuint)error.Length);
        Assert(rc == SshRustNative.SR_OK, $"sr_connect rc={rc}");
        try
        {
            ReadBanner(handle);
        }
        finally
        {
            SshRustNative.sr_disconnect(handle);
        }
    }

    private static void ReadBanner(long handle)
    {
        // Give the server a moment to send the shell banner / prompt, then poll.
        System.Threading.Thread.Sleep(800);
        var buf = new byte[64 * 1024];
        var gotAny = false;
        for (var i = 0; i < 50; i++)
        {
            var prc = SshRustNative.sr_poll_read(handle, buf, (nuint)buf.Length, out var outLen);
            if (prc == SshRustNative.SR_OK && outLen > 0)
            {
                Assert(outLen <= (nuint)buf.Length, $"read exceeded buffer capacity: {outLen}");
                gotAny = true;
                var text = Encoding.UTF8.GetString(buf, 0, (int)outLen);
                Console.WriteLine($"  [live] received {outLen} bytes: {Truncate(text)}");
                break;
            }
            if (prc == SshRustNative.SR_ERR_CLOSED)
            {
                break;
            }
            System.Threading.Thread.Sleep(100);
        }
        Assert(gotAny, "received no data after connect (server may not allow shell)");
    }

    private static string Truncate(string s)
    {
        return s.Length <= 200 ? s.Replace("\n", "\\n") : s.Substring(0, 200).Replace("\n", "\\n") + "...";
    }
}
