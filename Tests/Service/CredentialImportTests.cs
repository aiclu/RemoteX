using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using _1RM.Model.Protocol;
using _1RM.Model.Protocol.Base;
using _1RM.Service;
using _1RM.Service.RustFtp;
using _1RM.Utils;

namespace Tests.Service;

[TestClass]
public class CredentialImportTests
{
    [TestMethod]
    public void ShortBufferSuccessRetriesAndDecodesOnlyWrittenBytes()
    {
        var bytes = Encoding.UTF8.GetBytes("模拟输出");
        var calls = 0;
        var result = RustStringEncipher.ReadResult((IntPtr buffer, int capacity, out nint length) =>
        {
            calls++;
            length = calls switch { 1 => 8, 2 => 32, _ => bytes.Length };
            if (capacity >= length)
                Marshal.Copy(bytes, 0, buffer, bytes.Length);
            return 0;
        });
        Assert.AreEqual(3, calls);
        Assert.AreEqual("模拟输出", result);
    }

    [TestMethod]
    public void InvalidOrUnstableLengthsFailWithoutReturningTruncatedData()
    {
        foreach (var invalid in new nint[] { -1, Array.MaxLength + 1, 0 })
        {
            var calls = 0;
            Assert.ThrowsException<InvalidOperationException>(() =>
                RustStringEncipher.ReadResult((IntPtr buffer, int capacity, out nint length) =>
                {
                    calls++;
                    length = invalid == 0 ? capacity + 1 : invalid;
                    return 0;
                }));
            Assert.IsTrue(calls <= 4);
        }
    }

    [TestMethod]
    public void JsonImportRoundTripsAlternateCredentials()
    {
        TestInit.Init();
        UnSafeStringEncipher.Init("RemoteX.UnitTests.NonProduction");
        var original = new SSH { DisplayName = "Example", Address = "example.invalid", Password = "demo" };
        foreach (var size in new[] { 3, 4, 5, 19, 20, 21, 1024 })
            original.AlternateCredentials.Add(new Credential { Name = $"test-{size}", Password = new string('x', size) });
        original.AlternateCredentials.Add(new Credential { Name = "unicode", Password = "测试🔑" });
        var imported = (SSH)ItemCreateHelper.CreateFromJsonString(original.ToJsonString())!;
        imported.DecryptToConnectLevel();
        var copy = (SSH)imported.Clone();
        copy.EncryptToDatabaseLevel();
        var expected = original.AlternateCredentials.Select(c => c.Password).ToArray();
        Assert.AreEqual(expected.Length, copy.AlternateCredentials.Count);
        Assert.IsTrue(copy.AlternateCredentials.All(c => !string.IsNullOrEmpty(c.Password) && !expected.Contains(c.Password)));
        copy.DecryptToConnectLevel();
        CollectionAssert.AreEqual(expected, copy.AlternateCredentials.Select(c => c.Password).ToArray());
    }
}
