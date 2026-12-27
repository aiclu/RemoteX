using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ColorPickerWPF;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shawn.Utils.WpfResources.Theme.Styles;

namespace Tests.ViewModel;

[TestClass, DoNotParallelize]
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
