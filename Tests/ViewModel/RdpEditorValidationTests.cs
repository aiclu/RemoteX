using System;
using IoC = _1RM.IoC;
using _1RM.Model.Protocol;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.ViewModel;

[TestClass, DoNotParallelize]
public class RdpEditorValidationTests
{
    [TestMethod]
    public void AdditionalSettingsReportEachErrorOnceAndClearAfterCorrection()
    {
        var rdp = new RDP();
        string Validate(string text)
        {
            rdp.RdpControlAdditionalSettings = text;
            return rdp[nameof(RDP.RdpControlAdditionalSettings)];
        }

        Assert.AreEqual("", Validate(""));
        Assert.AreEqual(IoC.Translate("RdpInvalidCommandFormat"), Validate("missing separator"));
        Assert.AreEqual(IoC.Translate("RdpDuplicateParameter", "PinConnectionBar"),
            Validate("PinConnectionBar:i:1\r\nPinConnectionBar:i:0"));
        Assert.AreEqual(IoC.Translate("RdpExpectedInteger", "EnableAutoReconnect") + Environment.NewLine +
                        IoC.Translate("RdpInvalidCommandFormat"),
            Validate("EnableAutoReconnect:i:invalid\nbad format"));
        Assert.AreEqual("", Validate("EnableAutoReconnect:i:0\nPinConnectionBar:i:1"));
    }
}
