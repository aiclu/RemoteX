using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Xml.Linq;
using _1RM.Service;
using _1RM.Model.ProtocolRunner;
using _1RM.View.Settings.ProtocolConfig;
using _1RM.Service.DataSource.DAO;
using _1RM.View;
using _1RM.View.Settings.DataSource;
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
            configuration.Theme.ColorMode = "Light";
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

            Assert.IsTrue(FluentPage.GetScope(window));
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
    [DataRow(560.0, 13.0)]
    [DataRow(320.0, 20.0)]
    [DataRow(500.0, 20.0)]
    public void SelectButtonsFitBesideLongSourceDetails(double width, double fontSize) => WpfTestHost.Run(() =>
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
            FluentAppearanceService.ApplyPalette(dialog.Resources, dark: false, highContrast: false);
            FluentAppearanceService.ApplyAliases(dialog.Resources);
            FluentPage.SetNarrow(dialog, width < 720);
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

    [TestMethod]
    public void SourceFieldsDeferErrorsUntilVisitedButValidateContinuously() => WpfTestHost.Run(() =>
    {
        var resources = CreateResources(13);
        Application.Current.Resources.MergedDictionaries.Add(resources);
        try
        {
            var dictionary = new ResourceDictionary {
                Source = new Uri("/RemoteX;component/View/Settings/DataSource/DataSourceDialog.xaml", UriKind.Relative)
            };
            var parent = (DataSourceViewModel)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(DataSourceViewModel));
            parent.SourceConfigs = new();
            var model = new PgsqlSettingViewModel(parent);
            var root = new ContentControl { ContentTemplate = (DataTemplate)dictionary["NetworkSourceFields"], Content = model };
            root.Resources.MergedDictionaries.Add(dictionary);
            void Layout()
            {
                root.Measure(new Size(430, double.PositiveInfinity));
                root.Arrange(new Rect(0, 0, 430, root.DesiredSize.Height));
                root.UpdateLayout();
            }
            Layout();
            var fields = SessionHeaderFixture.Descendants<FluentValidatedField>(root).ToArray();
            var name = fields.Single(x => x.Content is TextBox { Name: "TbName" });
            var input = (TextBox)name.Content;
            var errors = (ItemsControl)name.Template.FindName("Errors", name);
            Assert.IsTrue(Validation.GetHasError(input));
            Assert.IsFalse(model.CmdSave.CanExecute(null));
            Assert.AreEqual(Visibility.Collapsed, errors.Visibility);
            Assert.IsNull(Validation.GetErrorTemplate(input));
            name.SetValue(FluentValidatedField.VisitedProperty, true);
            Layout();
            Assert.IsTrue(errors.HasItems);
            Assert.IsTrue(errors.TranslatePoint(new Point(), input).Y >= input.ActualHeight);
            input.SetCurrentValue(TextBox.TextProperty, "Demo");
            Layout();
            Assert.AreEqual("Demo", model.Name);
            Assert.IsFalse(errors.HasItems);
            var password = fields.Select(x => x.Content).OfType<_1RM.Controls.PasswordInput>().Single();
            model.UserName = "demo-user";
            password.SetCurrentValue(_1RM.Controls.PasswordInput.PasswordProperty, "synthetic-test-value");
            Assert.IsTrue(model.CmdSave.CanExecute(null));
            var port = fields.Select(x => x.Content).OfType<TextBox>().Single(x => x.Name == "TbPort");
            port.SetCurrentValue(TextBox.TextProperty, "99999");
            Assert.IsFalse(model.CmdSave.CanExecute(null));
            Assert.IsTrue(Validation.GetHasError(port));
            port.SetCurrentValue(TextBox.TextProperty, "5432");
            Assert.IsTrue(model.CmdSave.CanExecute(null));
            root.Content = new MysqlSettingViewModel(parent);
            Layout();
            Assert.IsFalse(name.Visited);
            Assert.IsFalse(errors.HasItems);
        }
        finally { Application.Current.Resources.MergedDictionaries.Remove(resources); }
    });

    [DataTestMethod]
    [DataRow(true, 270.0)]
    [DataRow(false, 360.0)]
    public void ExternalRunnerOptionsKeepMacroAndCommandBindings(bool ssh, double width) => WpfTestHost.Run(() =>
    {
        var resources = CreateResources(13);
        Application.Current.Resources.MergedDictionaries.Add(resources);
        try
        {
            // FluentForms bases its styles on the same inline App.xaml dictionary as production.
            var document = XDocument.Load(System.IO.Path.Combine(SessionHeaderFixture.FindRoot(), "Ui", "App.xaml"));
            var inline = document.Descendants().First(x => x.Name.LocalName == "ResourceDictionary" && !x.HasAttributes);
            foreach (var ns in document.Root!.Attributes().Where(x => x.IsNamespaceDeclaration))
                inline.SetAttributeValue(ns.Name, ns.Value);
            resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(inline.ToString()));
            using ExternalRunnerSettingsViewModel model = ssh
                ? new ExternalSshRunnerSettingsViewModel(new ExternalRunnerForSSH("demo", "SSH"), () => { })
                : new ExternalRunnerSettingsViewModel(new ExternalRunner("demo", "FTP"), () => { });
            model.ExternalRunner.MarcoNames.Add("MOCK");
            model.CmdAddEnvironmentVariable.Execute();
            model.CmdAddSpecialCharacter.Execute();
            ExternalRunnerSettingsBase page = ssh ? new ExternalSshRunnerSettings() : new ExternalRunnerSettings();
            page.DataContext = model;
            page.Measure(new Size(820, 900));
            page.Arrange(new Rect(0, 0, 820, 900));
            page.UpdateLayout();
            var combo = SessionHeaderFixture.Descendants<_1RM.Controls.AutoCompleteComboBox>(page).Single();
            Assert.AreSame(model.ExternalRunner.MarcoNames, combo.Selections);
            Assert.AreEqual(width, ((Grid)combo.Parent).ActualWidth, 0.1);
            var buttons = SessionHeaderFixture.Descendants<Button>(page).ToList();
            foreach (var command in new[] { model.CmdDelEnvironmentVariable, model.CmdDelSpecialCharacter })
            {
                var button = buttons.Single(x => x.Command == command);
                button.Command.Execute(button.CommandParameter);
            }
            Assert.AreEqual(0, model.ExternalRunner.EnvironmentVariables.Count);
            Assert.AreEqual(0, model.ExternalRunner.SpecialCharacters.Count);
            Assert.AreEqual(ssh ? 2 : 1, SessionHeaderFixture.Descendants<_1RM.Controls.BindableAvalonEditor>(page).Count());
        }
        finally { Application.Current.Resources.MergedDictionaries.Remove(resources); }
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
