using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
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
