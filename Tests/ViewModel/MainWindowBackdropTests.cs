using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using _1RM.View;

namespace Tests.ViewModel;

[TestClass]
public class MainWindowBackdropTests
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr window, int index);

    private static void AssertCustomCaption(IntPtr handle)
    {
        const int styleIndex = -16, extendedStyleIndex = -20;
        const int caption = 0x00C00000, thickFrame = 0x00040000, layered = 0x00080000;
        var style = GetWindowLong(handle, styleIndex);
        Assert.AreEqual(0, style & caption, "DWM must not paint a caption behind the WPF buttons.");
        Assert.AreEqual(thickFrame, style & thickFrame, "The frame must remain resizable.");
        Assert.AreEqual(0, GetWindowLong(handle, extendedStyleIndex) & layered, "Mica needs a non-layered window.");
    }

    [TestMethod]
    public void MainWindowKeepsOneNativeFrameAcrossAppearanceUpdates() => WpfTestHost.Run(() =>
    {
        var chrome = new WindowChrome { CaptionHeight = 0, GlassFrameThickness = new Thickness(1) };
        var window = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = false,
            ShowInTaskbar = false, ShowActivated = false, Width = 240, Height = 140 };
        WindowChrome.SetWindowChrome(window, chrome);
        try
        {
            var backdrop = new MainWindowBackdrop();
            Assert.IsFalse(backdrop.Apply(window, false));
            var handle = new WindowInteropHelper(window).EnsureHandle();
            AssertCustomCaption(handle);
            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621) || SystemParameters.HighContrast)
            {
                Assert.IsFalse(backdrop.Apply(window, false));
                Assert.AreSame(chrome, WindowChrome.GetWindowChrome(window));
                return;
            }
            WindowChrome? materialChrome = null;
            foreach (bool dark in new[] { false, false, true, false })
            {
                Assert.IsTrue(backdrop.Apply(window, dark));
                AssertCustomCaption(handle);
                var currentChrome = WindowChrome.GetWindowChrome(window);
                materialChrome ??= currentChrome;
                Assert.AreSame(materialChrome, currentChrome);
                Assert.AreEqual(WindowChrome.GlassFrameCompleteThickness, currentChrome.GlassFrameThickness);
                Assert.AreEqual(0, DwmGetWindowAttribute(handle, 38, out int material, sizeof(int)));
                Assert.AreEqual(2, material);
                Assert.AreEqual(0, DwmGetWindowAttribute(handle, 20, out int immersiveDark, sizeof(int)));
                Assert.AreEqual(dark, immersiveDark != 0);
            }
        }
        finally { window.Close(); }
    });
}
