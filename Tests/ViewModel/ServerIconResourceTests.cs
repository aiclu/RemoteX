using System;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.ViewModel;

[TestClass, DoNotParallelize]
public class ServerIconResourceTests
{
    [TestMethod]
    [DataRow("000_OS/001_Debian.png", 288, 150 * 1024)]
    [DataRow("001_APP/011_NoMachine.png", 45, 4 * 1024)]
    public void CompactIconsKeepTheirOriginalPackUris(string name, int size, int maxBytes) => WpfTestHost.Run(() =>
    {
        var uri = new Uri($"pack://application:,,,/RemoteX;component/Resources/Icons/{name}");
        using var stream = Application.GetResourceStream(uri).Stream;
        Assert.IsTrue(stream.Length <= maxBytes, $"{name} takes {stream.Length} bytes.");

        var image = new PngBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        Assert.AreEqual(size, image.PixelWidth);
        Assert.AreEqual(size, image.PixelHeight);
    });
}
