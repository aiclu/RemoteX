using System;
using System.Runtime.InteropServices;
using System.Text;
using _1RM.Service.RustSsh;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.ViewModel;

[TestClass, DoNotParallelize]
public class SshChallengeTests
{
    [TestMethod]
    public void PromptCallbackPreservesUnicodeAndHandlesCancellation()
    {
        const string prompt = "验证码：";
        const string answer = "  测试  ";
        var input = Marshal.StringToCoTaskMemUTF8(prompt);
        var output = Marshal.AllocHGlobal(64);
        try
        {
            var length = (nuint)Encoding.UTF8.GetByteCount(prompt);
            var callback = SshChallenge.Bind(text => text == prompt ? answer : null);
            var count = callback(input, length, output, 64);
            Assert.AreEqual(Encoding.UTF8.GetByteCount(answer), count);
            Assert.AreEqual(answer, Marshal.PtrToStringUTF8(output, count));
            Assert.AreEqual(-1, callback(input, length, output, 2));
            Assert.AreEqual(-1, SshChallenge.Bind(_ => null)(input, length, output, 64));
            Assert.AreEqual(-1, SshChallenge.Bind(_ => throw new InvalidOperationException())(input, length, output, 64));
        }
        finally
        {
            Marshal.FreeCoTaskMem(input);
            Marshal.FreeHGlobal(output);
        }
    }
}
