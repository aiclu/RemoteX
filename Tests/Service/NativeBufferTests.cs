using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using _1RM.Service.RustFtp;
using _1RM.Service.RustSsh;
using _1RM.Service.RustVnc;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.Service;

[TestClass]
public class NativeBufferTests
{
    // Match Rust (usize, *mut usize) at compile time, including on x64.
    private delegate int ReadBuffer(long handle, byte[] bytes, nuint capacity, out nuint length);

    [TestMethod]
    public void InvalidVncHandleReturnsNoFrame()
        => AssertInvalidHandle(VncRustNative.sr_vnc_get_frame, VncRustNative.SR_ERR_INVALID_HANDLE);

    [TestMethod]
    public void InvalidSshHandleReturnsNoOutput()
        => AssertInvalidHandle(SshRustNative.sr_poll_read, SshRustNative.SR_ERR_INVALID_HANDLE);

    [TestMethod]
    public void InvalidDirectoryHandlesResetNativeLengthsForBothProtocols()
    {
        foreach (var list in new RustFtpBridge.ListCall[] { FtpRustNative.sr_ftp_list, FtpRustNative.sr_sftp_list })
        {
            var error = new byte[128];
            int rc = list(-1, "/", new byte[1], 1, out var length, error, (nuint)error.Length);
            Assert.AreEqual(FtpRustNative.SR_ERR_CONNECT, rc);
            Assert.AreEqual((nuint)0, length);
            Assert.AreNotEqual((byte)0, error[0]);
        }
    }

    [TestMethod]
    public Task BuiltInFtpDoesNotSendLoginOnPlaintextFallback() => CheckFtpRefusal(null);

    private static async Task CheckFtpRefusal(X509Certificate2? certificate)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var port = (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
        var client = Task.Run(() =>
        {
            using var session = RustFtpBridge.ConnectFtp("127.0.0.1", port, "demo", "demo");
        });
        using var peer = await listener.AcceptTcpClientAsync(timeout.Token);
        using var stream = peer.GetStream();
        using var reader = new StreamReader(stream);
        await stream.WriteAsync("220 test server\r\n"u8.ToArray(), timeout.Token);
        Assert.AreEqual("AUTH TLS", await reader.ReadLineAsync(timeout.Token));
        if (certificate == null)
        {
            await stream.WriteAsync("534 TLS unavailable\r\n"u8.ToArray(), timeout.Token);
            Assert.IsNull(await reader.ReadLineAsync(timeout.Token));
        }
        else
        {
            await stream.WriteAsync("234 Starting TLS\r\n"u8.ToArray(), timeout.Token);
            using var tls = new SslStream(stream);
            try
            {
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                {
                    ServerCertificate = certificate, EnabledSslProtocols = SslProtocols.Tls12
                }, timeout.Token);
                Assert.AreEqual(0, await tls.ReadAsync(new byte[512], timeout.Token));
            }
            catch (Exception e) when (e is AuthenticationException or IOException)
            {
                // Depending on the TLS provider a rejected client handshake can
                // surface as a server-side TLS alert or a closed transport.
            }
        }
        var error = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => client.WaitAsync(timeout.Token));
        StringAssert.Contains(error.Message, "AUTH TLS:");
        if (certificate != null)
            StringAssert.Contains(error.Message, "Secure error");
    }

    [TestMethod]
    public async Task BuiltInFtpRejectsUntrustedCertificateEvenWhenAddressMatches()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        // Windows Schannel needs a non-ephemeral server key. Dispose the temporary
        // import with the test and never install the certificate as a trust root.
        using var certificate = X509CertificateLoader.LoadPkcs12(generated.Export(X509ContentType.Pkcs12),
            (string?)null, X509KeyStorageFlags.UserKeySet);
        await CheckFtpRefusal(certificate);
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    public async Task VncMissingPasswordReachesHostWithoutAnAuthenticationAttempt(string? password)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var port = (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
        var error = new byte[256];
        var rc = VncRustNative.sr_vnc_connect("127.0.0.1", port, password, 5, out var handle,
            error, (nuint)error.Length);
        Assert.AreEqual(VncRustNative.SR_OK, rc);
        try
        {
            using var peer = await listener.AcceptTcpClientAsync(timeout.Token);
            using var stream = peer.GetStream();
            byte[] offer = [.. "RFB 003.008\n"u8, 1, 2]; // Password required, no challenge sent.
            await stream.WriteAsync(offer, timeout.Token);
            var version = new byte[12];
            await stream.ReadExactlyAsync(version, timeout.Token);
            CollectionAssert.AreEqual("RFB 003.008\n"u8.ToArray(), version);
            do
            {
                await Task.Delay(10, timeout.Token);
                rc = VncRustNative.sr_vnc_poll(handle, error, (nuint)error.Length);
            } while (rc == VncRustNative.SR_ERR_CONNECT);
            Assert.AreEqual(VncRustNative.SR_ERR_CLOSED, rc);
            Assert.AreEqual(VncRustNative.PasswordRequired, Encoding.UTF8.GetString(error).TrimEnd('\0'));
            Assert.AreEqual(0, await stream.ReadAsync(new byte[1], timeout.Token));
        }
        finally
        {
            VncRustNative.sr_vnc_disconnect(handle);
        }
    }

    [TestMethod]
    public async Task VncFrameReportsRequiredLengthAndCopiesOnlyCompletePixels()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var port = (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
        var error = new byte[256];
        var rc = VncRustNative.sr_vnc_connect("127.0.0.1", port, null, 5, out var handle,
            error, (nuint)error.Length);
        Assert.AreEqual(VncRustNative.SR_OK, rc);
        try
        {
            using var peer = await listener.AcceptTcpClientAsync(timeout.Token);
            using var stream = peer.GetStream();
            // Fixed server replies for RFB 3.8 with a single 2x1 raw rectangle.
            byte[] reply =
            [
                .. "RFB 003.008\n"u8, 1, 1, 0, 0, 0, 0, // None, security result OK
                0, 2, 0, 1, 32, 24, 0, 1, 0, 255, 0, 255, 0, 255, 16, 8, 0, 0, 0, 0,
                0, 0, 0, 0, // empty desktop name
                0, 0, 0, 1, 0, 0, 0, 0, 0, 2, 0, 1, 0, 0, 0, 0,
                1, 2, 3, 255, 4, 5, 6, 255
            ];
            await stream.WriteAsync(reply, timeout.Token);
            while (true)
            {
                rc = VncRustNative.sr_vnc_poll(handle, error, (nuint)error.Length);
                Assert.IsTrue(rc is VncRustNative.SR_OK or VncRustNative.SR_ERR_CONNECT);
                Assert.AreEqual(VncRustNative.SR_OK, VncRustNative.sr_vnc_frame_seq(handle, out var sequence));
                if (sequence > 0) break;
                await Task.Delay(10, timeout.Token);
            }

            rc = VncRustNative.sr_vnc_get_frame(handle, Array.Empty<byte>(), 0, out var length);
            Assert.AreEqual(VncRustNative.SR_ERR_INVALID_ARG, rc);
            Assert.AreEqual((nuint)8, length);

            byte[] buffer = [0, 0, 0, 0, 0, 0, 0, 0, 42];
            rc = VncRustNative.sr_vnc_get_frame(handle, buffer, 7, out length);
            Assert.AreEqual(VncRustNative.SR_ERR_INVALID_ARG, rc);
            Assert.AreEqual((nuint)8, length);
            CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 42 }, buffer);

            rc = VncRustNative.sr_vnc_get_frame(handle, buffer, 8, out length);
            Assert.AreEqual(VncRustNative.SR_OK, rc);
            Assert.AreEqual((nuint)8, length);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 255, 4, 5, 6, 255, 42 }, buffer);
        }
        finally
        {
            VncRustNative.sr_vnc_disconnect(handle);
        }
    }

    private static void AssertInvalidHandle(ReadBuffer read, int expectedError)
    {
        byte[] buffer = [0xAB, 0xCD];
        nuint length = nuint.MaxValue;
        var result = read(-999, buffer, (nuint)buffer.Length, out length);
        Assert.AreEqual(expectedError, result);
        Assert.AreEqual((nuint)0, length);
        CollectionAssert.AreEqual(new byte[] { 0xAB, 0xCD }, buffer);
    }
}
