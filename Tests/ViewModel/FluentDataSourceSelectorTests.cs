using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using _1RM.Service;
using _1RM.Service.DataSource.DAO;
using _1RM.View;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RemoteX.UiTesting;
using Shawn.Utils.Wpf;
using IoC = _1RM.IoC;

namespace Tests.ViewModel;

[TestClass, DoNotParallelize]
public class FluentDataSourceSelectorTests
{
    private const string ExampleSourceName = "SQLite 测试库";

    [TestMethod]
    public void OpeningTheSelectorKeepsTheTitleAndSourceNamesVisible() => WpfTestHost.Run(() =>
    {
        var previousPaths = AppPathHelper.Instance;
        var previousIoC = IoC.GetByType;
        var resources = CreateResources(fontSize: 14);
        Application.Current.Resources.MergedDictionaries.Add(resources);
        FluentAppearanceService? appearance = null;
        Window? window = null;
        try
        {
            var profile = TestInit.CreateDirectory();
            AppPathHelper.Instance = new AppPathHelper(profile, profile);
            var configuration = new _1RM.Service.Configuration();
            configuration.Theme.Fluent.Enabled = true;
            configuration.Theme.Fluent.Theme = "Light";
            appearance = new FluentAppearanceService(new ConfigurationService(new KeywordMatchService(), configuration));
            IoC.GetByType = (type, key) => type == typeof(FluentAppearanceService) ? appearance : previousIoC(type, key);

            window = CreateDialog();
            window.ShowActivated = false;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -10000;
            window.Top = -10000;
            window.Opacity = 0;
            window.Show();
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            Assert.IsTrue(FluentPage.GetActive(window));
            var availableWidth = ScreenInfoEx.GetCurrentScreen(window).VirtualWorkingArea.Width - 24;
            Assert.IsTrue(window.ActualWidth >= Math.Min(500, availableWidth) - 1,
                $"The selector opened at {window.ActualWidth} DIP even though the display had room for the full dialog.");
            AssertReadableLabels((FrameworkElement)window.Content);
        }
        finally
        {
            window?.Close();
            appearance?.Dispose();
            IoC.GetByType = previousIoC;
            AppPathHelper.Instance = previousPaths;
            Application.Current.Resources.MergedDictionaries.Remove(resources);
        }
    });

    [DataTestMethod]
    [DataRow(560.0, 13.0, true)]
    [DataRow(320.0, 20.0, true)]
    [DataRow(500.0, 20.0, false)]
    public void SelectButtonsFitBesideLongSourceDetails(double width, double fontSize, bool fluent) => WpfTestHost.Run(() =>
    {
        var resources = CreateResources(fontSize);
        Application.Current.Resources.MergedDictionaries.Add(resources);
        Window? window = null;
        try
        {
            window = CreateDialog();
            var dialog = (FrameworkElement)window.Content;
            dialog.DataContext = window.DataContext;
            window.Content = null;
            dialog.Resources.MergedDictionaries.Add(window.Resources);
            if (fluent)
            {
                FluentAppearanceService.ApplyPalette(dialog.Resources, dark: false, highContrast: false);
                FluentAppearanceService.ApplyAliases(dialog.Resources);
            }
            FluentPage.SetActive(dialog, fluent);
            FluentPage.SetNarrow(dialog, fluent && width < 720);
            dialog.Resources["FluentDialogBodyMaxHeight"] = 400.0;

            dialog.Measure(new Size(width, double.PositiveInfinity));
            dialog.Arrange(new Rect(0, 0, width, dialog.DesiredSize.Height));
            dialog.UpdateLayout();
            AssertReadableLabels(dialog);
            var list = SessionHeaderFixture.Descendants<ListBox>(dialog).Single();
            var viewport = SessionHeaderFixture.Descendants<ScrollContentPresenter>(list).Single();
            var buttons = SessionHeaderFixture.Descendants<Button>(list).Where(button => Equals(button.Content, "选择")).ToArray();
            Assert.AreEqual(3, buttons.Length);
            Assert.AreEqual(2, buttons.Count(button => button.IsEnabled));

            foreach (var button in buttons)
            {
                var buttonX = button.TranslatePoint(new Point(), viewport).X;
                Assert.IsTrue(buttonX >= -0.5 && buttonX + button.RenderSize.Width <= viewport.ActualWidth + 0.5,
                    "The entire Select button should fit inside the list viewport.");
                Assert.IsTrue(button.RenderSize.Width >= button.DesiredSize.Width - button.Margin.Left - button.Margin.Right - 0.5,
                    "The Select label should have room for its full width.");
                Assert.IsTrue(button.TranslatePoint(new Point(button.RenderSize.Width, 0), dialog).X <= width + 0.5);
            }
        }
        finally
        {
            window?.Close();
            Application.Current.Resources.MergedDictionaries.Remove(resources);
        }
    });

    private static ResourceDictionary CreateResources(double fontSize)
    {
        var resources = new ResourceDictionary();
        foreach (var path in new[]
        {
            "Shawn.Utils.WpfResources;component/Converter/Converter.xaml",
            "Shawn.Utils.WpfResources;component/Theme/Basic/Default.xaml",
            "Shawn.Utils.WpfResources;component/Theme/DefaultTheme.xaml",
            "RemoteX;component/Resources/Converter/Converter.xaml",
            "RemoteX;component/Resources/Icons/SVG.xaml",
            "RemoteX;component/Resources/Languages/zh-cn.xaml",
        })
            resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/" + path) });

        resources["GlobalFontSizeBody"] = fontSize;
        resources["GlobalFontSizeSubtitle"] = Math.Min(20, fontSize + 2);
        resources["GlobalFontSizeTitle"] = Math.Min(20, fontSize + 6);
        return resources;
    }

    private static Window CreateDialog()
    {
        var window = (Window)Application.LoadComponent(new Uri("/RemoteX;component/View/Editor/DataSourceSelectorView.xaml", UriKind.Relative));
        window.DataContext = new
        {
            SourceConfigs = new[]
            {
                new { DataSourceName = "Local", Description = @".\RemoteX.db", IsWritable = true, Status = EnumDatabaseStatus.OK },
                new { DataSourceName = ExampleSourceName, Description = "Host=" + new string('x', 280), IsWritable = true, Status = EnumDatabaseStatus.OK },
                new { DataSourceName = new string('名', 32), Description = "Host=" + new string('y', 280), IsWritable = false, Status = EnumDatabaseStatus.OK },
            },
        };
        return window;
    }

    private static void AssertReadableLabels(FrameworkElement dialog)
    {
        var labels = SessionHeaderFixture.Descendants<TextBlock>(dialog).ToArray();
        var title = (string)dialog.FindResource("Please select a Data Source");
        foreach (var text in new[] { title, "Local", ExampleSourceName })
        {
            var label = labels.Single(label => label.Text == text);
            var typeface = new Typeface(label.FontFamily, label.FontStyle, label.FontWeight, label.FontStretch);
            var formatted = new FormattedText(text, label.Language.GetSpecificCulture(), label.FlowDirection, typeface,
                label.FontSize, label.Foreground, VisualTreeHelper.GetDpi(label).PixelsPerDip);
            Assert.IsTrue(label.ActualWidth >= formatted.Width - 1,
                $"'{text}' needs {formatted.Width:F1} DIP and only has {label.ActualWidth:F1} DIP available.");
        }
    }
}
