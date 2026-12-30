using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml.Linq;
using _1RM.Service;
using _1RM.View;
using _1RM.View.Settings;
using _1RM.View.Settings.CredentialVault;
using _1RM.View.Settings.DataSource;
using _1RM.View.Settings.General;
using _1RM.View.Settings.ProtocolConfig;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RemoteX.UiTesting;

namespace Tests.ViewModel;

[TestClass, TestCategory("FluentPreview"), DoNotParallelize]
public class FluentSettingsTests
{
    private sealed class Navigation : INotifyPropertyChanged
    {
        private EnumMainWindowPage _page = EnumMainWindowPage.SettingsTheme;
        public EnumMainWindowPage NavigationPage
        {
            get => _page;
            set
            {
                if (_page == value) return;
                _page = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NavigationPage)));
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
        public object? SelectedViewModel => null;
        public ICommand? CmdSaveAndGoBack => null;
    }

    private sealed class Options
    {
        public bool ConfirmBeforeClosingSession { get; set; } = true;
        public bool CanConfigureUpdates => false;
        public bool DoNotCheckNewVersion { get; set; } = true;
        public string LogPath => "synthetic-only";
        public Shawn.Utils.SimpleLogHelper.EnumLogLevel LogLevel { get; set; }
    }

    private sealed class RunnerOptions
    {
        public string[] Protocols { get; } = ["VNC", "SSH", "SFTP", "FTP"];
        public string SelectedProtocol { get; set; } = "VNC";
        public object[] Runners => [];
        public object? SelectedRunner { get; set; }
    }

    private static void WithView(Action<SettingsPageView, ContentControl, Navigation> verify) => WpfTestHost.Run(() =>
    {
        var app = Application.Current;
        var resources = new ResourceDictionary();
        foreach (var path in new[]
        {
            "Shawn.Utils.WpfResources;component/Converter/Converter.xaml",
            "Shawn.Utils.WpfResources;component/Theme/Basic/Default.xaml",
            "Shawn.Utils.WpfResources;component/Theme/DefaultTheme.xaml",
            "RemoteX;component/Resources/Converter/Converter.xaml",
            "RemoteX;component/Resources/Icons/SVG.xaml",
            "RemoteX;component/Resources/Languages/zh-cn.xaml"
        })
            resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/" + path) });
        resources[Stylet.Xaml.View.ViewManagerResourceKey] = new Stylet.ViewManager(new Stylet.ViewManagerConfig
        {
            ViewFactory = _ => new ContentControl(), ViewAssemblies = [typeof(FluentSettingsTests).Assembly]
        });
        resources["GlobalFontSizeBody"] = 13d;
        resources["GlobalFontSizeSmall"] = 12d;
        resources["GlobalFontSizeTitle"] = 18d;
        app.Resources.MergedDictionaries.Add(resources);
        Window? window = null;
        try
        {
            var document = XDocument.Load(Path.Combine(SessionHeaderFixture.FindRoot(), "Ui/App.xaml"));
            var inline = document.Descendants().First(x => x.Name.LocalName == "ResourceDictionary" && !x.HasAttributes);
            foreach (var ns in document.Root!.Attributes().Where(a => a.IsNamespaceDeclaration))
                inline.SetAttributeValue(ns.Name, ns.Value);
            resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(inline.ToString()));
            var shell = new SettingsPageView();
            var presenter = (ContentControl)shell.FindName("SettingsContent");
            BindingOperations.ClearBinding(presenter, Stylet.Xaml.View.ModelProperty);
            var model = new Navigation();
            shell.DataContext = model;
            window = new Window
            {
                Content = shell, Width = 960, Height = 470, WindowStyle = WindowStyle.None,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000,
                ShowInTaskbar = false, ShowActivated = false, Opacity = 0
            };
            window.Show();
            Layout(shell);
            verify(shell, presenter, model);
        }
        finally
        {
            window?.Close();
            app.Resources.MergedDictionaries.Remove(resources);
        }
    });

    private static void Layout(FrameworkElement page)
    {
        page.UpdateLayout();
        page.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        page.UpdateLayout();
    }

    [TestMethod]
    public void LocalizedSearchChangesCategoryScrollsToCardAndDoesNotEditValues() => WithView((shell, content, model) =>
    {
        var search = (TextBox)shell.FindName("Search");
        var matches = (ListBox)shell.FindName("Matches");
        var categories = (ListBox)shell.FindName("Categories");
        var selector = (ComboBox)shell.FindName("PageSelector");
        var options = new Options();
        model.PropertyChanged += (_, _) =>
        {
            if (model.NavigationPage == EnumMainWindowPage.SettingsGeneral)
                content.Content = new GeneralSettingView { DataContext = options };
        };
        search.Text = "日志";
        Layout(shell);
        Assert.AreEqual(2, matches.Items.Count);
        var open = SessionHeaderFixture.Descendants<Button>(matches).First();
        Assert.IsTrue(open.ActualWidth >= matches.ActualWidth - 12);
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Layout(shell);
        Assert.AreEqual(EnumMainWindowPage.SettingsGeneral, model.NavigationPage);
        Assert.AreEqual(model.NavigationPage, categories.SelectedValue);
        Assert.AreEqual(model.NavigationPage, selector.SelectedValue);
        Assert.AreEqual("", search.Text);
        Assert.AreEqual(Visibility.Visible, content.Visibility);
        var general = (GeneralSettingView)content.Content;
        var card = (SettingCard)general.FindName("LogFile");
        var scroll = (ScrollViewer)general.Content;
        Assert.IsTrue(scroll.VerticalOffset > 0);
        var y = card.TranslatePoint(new Point(), scroll).Y;
        Assert.IsTrue(y >= -1 && y + card.ActualHeight <= scroll.ViewportHeight + 1, $"Log card not visible at {y}.");
        Assert.AreEqual("synthetic-only", SessionHeaderFixture.Descendants<TextBox>(card).Single().Text);
        Assert.IsTrue(options.ConfirmBeforeClosingSession);
        Assert.IsFalse(SessionHeaderFixture.Descendants<CheckBox>((SettingCard)general.FindName("Updates")).Single().IsEnabled);
        search.Text = "synthetic-only";
        Assert.AreEqual(0, matches.Items.Count);
        search.Text = "启动器 拼音";
        Assert.AreEqual(1, matches.Items.Count);
        search.Text = "sFtP";
        Assert.AreEqual(1, matches.Items.Count);
        search.Text = "终端 SSH";
        Assert.AreEqual(1, matches.Items.Count);
        search.Text = "  ";
        Assert.AreEqual(Visibility.Visible, content.Visibility);
        Assert.AreEqual(EnumMainWindowPage.SettingsGeneral, model.NavigationPage);
    });

    [TestMethod]
    public void EscapeDismissesSettingsSearchWithoutNavigatingOrSaving() => WithView((shell, content, model) =>
    {
        var original = new Border();
        content.Content = original;
        var search = (TextBox)shell.FindName("Search");
        var matches = (ListBox)shell.FindName("Matches");
        foreach (var text in new[] { "快速连接历史", "找不到的设置" })
        {
            search.Text = text;
            Layout(shell);
            Assert.AreEqual(text == "快速连接历史" ? 1 : 0, matches.Items.Count);
            Assert.AreEqual(Visibility.Hidden, content.Visibility);
            var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(search)!, 0, Key.Escape)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            search.RaiseEvent(escape);
            Layout(shell);
            Assert.IsTrue(escape.Handled);
            Assert.AreEqual(string.Empty, search.Text);
            Assert.AreEqual(EnumMainWindowPage.SettingsTheme, model.NavigationPage);
            Assert.AreSame(original, content.Content);
            Assert.IsTrue(content.IsVisible);
        }
    });

    [TestMethod]
    public void ProtocolSearchOpensOnlyTheRequestedTabAndPreservesSelectionBinding() => WithView((shell, content, model) =>
    {
        var options = new RunnerOptions();
        var page = new ProtocolRunnerSettingsPageView { DataContext = options };
        model.PropertyChanged += (_, _) => content.Content = page;
        var search = (TextBox)shell.FindName("Search");
        var matches = (ListBox)shell.FindName("Matches");
        foreach (var protocol in new[] { "SFTP", "FTP", "SSH" })
        {
            var previous = options.SelectedProtocol;
            search.Text = "协议 " + protocol.ToLowerInvariant();
            Layout(shell);
            Assert.AreEqual(previous, options.SelectedProtocol);
            Assert.AreEqual(1, matches.Items.Count);
            var open = SessionHeaderFixture.Descendants<Button>(matches).First();
            open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Layout(shell);
            Assert.AreEqual(EnumMainWindowPage.SettingsRunners, model.NavigationPage);
            Assert.AreEqual(protocol, options.SelectedProtocol);
            var tabs = (ListBox)page.FindName("ProtocolSelector");
            Assert.IsNotNull(tabs.GetBindingExpression(Selector.SelectedItemProperty));
        }
    });

    [TestMethod]
    public void LayoutKeepsOneEditorWhenSwitchingBetweenSidebarAndCompactNavigation() => WithView((shell, content, model) =>
    {
        var general = new GeneralSettingView { DataContext = new Options() };
        content.Content = general;
        model.NavigationPage = EnumMainWindowPage.SettingsGeneral;
        var categories = (ListBox)shell.FindName("Categories");
        var selector = (ComboBox)shell.FindName("PageSelector");
        var choice = (SettingCard)general.FindName("CloseBehavior");
        var toggle = (CheckBox)((SettingCard)general.FindName("SessionConfirmation")).Content;
        foreach (var width in new[] { 920, 300, 840, 560, 900 })
        {
            Window.GetWindow(shell).Width = width;
            Layout(shell);
            Assert.AreEqual(width >= 720, categories.IsVisible);
            Assert.AreEqual(width < 720, selector.IsVisible);
            Assert.AreEqual(width < 720, choice.Stacked);
            Assert.AreSame(general, content.Content);
            Assert.IsTrue(choice.ActualWidth > 0);
            Assert.IsTrue(((ComboBox)choice.Content).ActualWidth <= choice.ActualWidth);
            Assert.IsNotNull(toggle.Template.FindName("Thumb", toggle));
            Assert.AreEqual(true, toggle.IsChecked);
        }
        toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
        Assert.IsFalse(((Options)general.DataContext).ConfirmBeforeClosingSession);
        selector.SetCurrentValue(Selector.SelectedValueProperty, EnumMainWindowPage.SettingsCredentialVault);
        Assert.AreEqual(EnumMainWindowPage.SettingsCredentialVault, model.NavigationPage);
        Assert.IsNotNull(selector.GetBindingExpression(Selector.SelectedValueProperty));
    });

    [TestMethod]
    public void StorageListsRespectReadOnlyAndLocalRestrictionsAndDoNotRenderSecrets() => WithView((shell, content, model) =>
    {
        var vault = new CredentialVaultView();
        vault.InitializeComponent();
        var items = Enumerable.Range(0, 1200).Select(i => new
        {
            DataSource = new { DataSourceName = "Shared", IsWritable = false },
            Credential = new { Name = $"Work {i}", UserName = "Demo", Password = "never-render", PrivateKeyPath = "never-render" }
        }).ToArray();
        vault.DataContext = new { Credentials = items };
        content.Content = vault;
        Layout(shell);
        var list = (ListBox)vault.FindName("Vault");
        var visible = SessionHeaderFixture.Descendants<ListBoxItem>(list).Count();
        Assert.IsTrue(visible is > 0 and < 100, $"Realized {visible} items.");
        Assert.IsTrue(SessionHeaderFixture.Descendants<Button>(list).All(x => !x.IsEnabled));
        var labels = SessionHeaderFixture.Descendants<TextBlock>(list).ToArray();
        Assert.IsFalse(labels.Any(x => x.Text.Contains("never-render")));
        Assert.IsTrue(labels.Any(x => x.Text == "私钥"));
        list.ScrollIntoView(list.Items[^1]);
        Layout(shell);
        Assert.IsNotNull(list.ItemContainerGenerator.ContainerFromIndex(items.Length - 1));
        Assert.IsTrue(SessionHeaderFixture.Descendants<ListBoxItem>(list).Count() < 100);
        Assert.IsTrue(SessionHeaderFixture.Descendants<TextBlock>(list).Any(x => x.Text == "Work 1199"));
        Assert.IsTrue(SessionHeaderFixture.Descendants<Button>(list).All(x => !x.IsEnabled));
        var sources = new DataSourceView();
        sources.InitializeComponent();
        sources.DataContext = new { SourceConfigs = new[] { new { DataSourceName = "Local", DatabaseType = "SQLite",
            IsWritable = true, Status = _1RM.Service.DataSource.DAO.EnumDatabaseStatus.OK, Description = "Example", StatusInfo = "OK" } } };
        content.Content = sources;
        Layout(shell);
        var buttons = SessionHeaderFixture.Descendants<Button>(sources).ToArray();
        Assert.IsFalse(buttons.Single(x => Equals(x.Content, "删除")).IsEnabled);
        Assert.IsTrue(buttons.Single(x => Equals(x.Content, "编辑")).IsEnabled);
        CollectionAssert.AreEquivalent(new[] { "PostgreSQL", "MySQL" },
            buttons.Select(b => b.CommandParameter).OfType<string>().ToArray());
    });

    [TestMethod]
    public void SettingsPaletteUsesSystemColorsInHighContrast() => WpfTestHost.Run(() =>
    {
        var palette = new ResourceDictionary();
        FluentAppearanceService.ApplyPalette(palette, true, true);
        Assert.AreSame(SystemColors.WindowBrush, palette["FluentCard"]);
        Assert.AreSame(SystemColors.WindowTextBrush, palette["FluentCardStroke"]);
        Assert.AreSame(SystemColors.HighlightBrush, palette["FluentControlAccent"]);
        Assert.AreSame(SystemColors.HighlightBrush, palette["FluentNavigationSurface"]);
        Assert.AreSame(SystemColors.HighlightTextBrush, palette["FluentNavigationAccent"]);
    });
}
