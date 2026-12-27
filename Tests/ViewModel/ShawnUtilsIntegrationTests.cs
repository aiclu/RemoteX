using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ColorPickerWPF;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shawn.Utils.Wpf.Image;
using Shawn.Utils.WpfResources.Theme.Styles;

namespace Tests.ViewModel;

[TestClass, DoNotParallelize]
[TestCategory("FluentPreview")]
public class ShawnUtilsIntegrationTests
{
    [TestMethod]
    public void SharedThemeAndEditorColorPickerLoadTheirPackagedResources() => WpfTestHost.Run(() =>
    {
        var theme = new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Shawn.Utils.WpfResources;component/Theme/DefaultTheme.xaml")
        };
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        dictionaries.Add(theme);
        try
        {
            Assert.AreSame(theme["ButtonPrimaryStyle"], ((Style)theme[typeof(Button)]).BasedOn);
            Assert.IsInstanceOfType<Style>(theme["ButtonAccentStyle"]);
            Assert.IsInstanceOfType<Style>(theme["ScrollViewMiniStyle"]);
            Assert.IsInstanceOfType<Style>(theme["ScrollViewAccentStyle"]);
            Assert.IsInstanceOfType<Style>(theme["ScrollBarAccentStyle"]);
            foreach (var type in new[] { typeof(CheckBox), typeof(ComboBox), typeof(ListViewItem), typeof(PasswordBox) })
                Assert.AreEqual(type, ((Style)theme[type]).TargetType);

            var row = new ColorPickRowPopup { HexColor = "#804080C0" };
            var picker = (ColorPickerControl4Popup)row.FindName("ColorPicker");
            var image = (Image)picker.FindName("SampleImage");
            var bitmap = (BitmapSource)image.Source;
            Assert.IsTrue(bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0);
            Assert.AreEqual(Color.FromArgb(128, 64, 128, 192), picker.Color);

            picker.SetColor(Colors.Orange);
            Assert.AreEqual("#FFFFA500", row.HexColor);
        }
        finally
        {
            dictionaries.Remove(theme);
        }
    });

    [TestMethod]
    public void RemoteFileAndFolderIconsAreReadyForUseAcrossThreads() => WpfTestHost.Run(() =>
    {
        foreach (var icon in new[]
        {
            SystemIconHelper.GetIcon("", isDir: true),
            SystemIconHelper.GetIcon(".zip", isFile: true),
            SystemIconHelper.GetIcon(".tmz"),
            SystemIconHelper.GetIcon(".*", isFile: true)
        })
        {
            Assert.IsNotNull(icon);
            Assert.IsTrue(icon.IsFrozen && icon.PixelWidth > 0 && icon.PixelHeight > 0);
        }
    });

    [TestMethod]
    public void EditorIconRoundTripsAndReleasesTheSourceFile() => WpfTestHost.Run(() =>
    {
        var directory = TestInit.CreateDirectory();
        var path = Path.Combine(directory, "icon.png");
        try
        {
            var source = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgra32, null,
                new byte[] { 0, 0, 255, 255, 255, 0, 0, 255 }, 8);
            File.WriteAllBytes(path, Convert.FromBase64String(source.ToBase64()));
            using var image = NetImageProcessHelper.ReadImgFile(path);
            Assert.IsNotNull(image);
            File.Delete(path);
            var bitmap = image.ToBitmapSource();
            Assert.AreEqual(2, bitmap.PixelWidth);
            Assert.AreEqual(1, bitmap.PixelHeight);
            using var copy = Convert.FromBase64String(bitmap.ToBase64()).BitmapFromBytes();
            Assert.AreEqual(255, copy.GetPixel(0, 0).R);
            Assert.AreEqual(255, copy.GetPixel(1, 0).B);
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(directory);
        }
    });

    private sealed class TestWindow : WindowChromeBase
    {
        public void InitializeWithoutHandle() => OnSourceInitialized(EventArgs.Empty);
    }

    [TestMethod]
    public void WindowChromeToleratesAnUnavailablePresentationSource() => WpfTestHost.Run(() =>
    {
        var window = new TestWindow();
        try
        {
            Assert.IsNull(PresentationSource.FromVisual(window));
            window.InitializeWithoutHandle();
        }
        finally
        {
            window.Close();
        }
    });
}
