using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using _1RM.Service;
using _1RM.Service.DataSource.DAO;
using _1RM.View;
using _1RM.View.Settings;
using _1RM.View.Settings.CredentialVault;
using _1RM.View.Settings.DataSource;
using _1RM.View.Settings.General;
using _1RM.View.Settings.ProtocolConfig;
using _1RM.View.Settings.Theme;
using RemoteX.UiTesting;
using static _1RM.View.EnumMainWindowPage;

partial class Program
{
    // Keep all editable values in memory and fail the fixture if a live command is called.
    private sealed class GeneralOptions
    {
        public Dictionary<string, string> Languages { get; } = new() { ["zh-cn"] = "简体中文 (zh-CN)", ["en-us"] = "English" };
        public string Language { get; set; } = "zh-cn";
        public bool AppStartAutomatically { get; set; } = true;
        public int CloseButtonBehavior { get; set; } = 1;
        public bool ConfirmBeforeClosingSession { get; set; } = true;
        public bool ShowSessionIconInSessionWindow { get; set; } = true;
        public bool TabWindowCloseButtonOnLeft { get; set; }
        public bool TabWindowSetFocusToLocalDesktopOnMouseLeaveRdpWindow { get; set; }
        public bool CopyPortWhenCopyAddress { get; set; }
        public bool TerminalCopyOnSelect { get; set; } = true;
        public bool CanConfigureUpdates { get; set; }
        public bool DoNotCheckNewVersion { get; set; } = true;
        public string LogPath => @"C:\Example\RemoteX\.logs\RemoteX.log.md";
        public Shawn.Utils.SimpleLogHelper.EnumLogLevel LogLevel { get; set; } = Shawn.Utils.SimpleLogHelper.EnumLogLevel.Warning;
        public ICommand CmdExploreTo { get; } = new NoOpCommand();
        public ICommand CmdSelectLogFilePath { get; } = new NoOpCommand();
        public ICommand CmdResetLogFilePath { get; } = new NoOpCommand();
    }

    private sealed class Typography
    {
        public AppearanceFixture Appearance { get; } = new();
        public string[] FontFamilies => new[] { "Microsoft YaHei", "Segoe UI" };
        public string FontFamily { get; set; } = "Microsoft YaHei";
        public ThemeSettingViewModel.FontSizeOption[] FontSizeOptions { get; } =
            [new() { Name = "M", Size = 12 }, new() { Name = "L", Size = 14 }];
        public ThemeSettingViewModel.FontSizeOption FontSize { get; set; }
        public Typography() => FontSize = FontSizeOptions[1];
    }

    private sealed record Source(string DataSourceName, string DatabaseType, string Description, bool IsWritable,
        EnumDatabaseStatus Status = EnumDatabaseStatus.OK, string StatusInfo = "OK");
    private sealed record Account(string Name, string UserName, string Password, string PrivateKeyPath);
    private sealed class Storage
    {
        public Source[] SourceConfigs { get; } =
        [
            new("Local", "SQLite", @"C:\Example\RemoteX\RemoteX.db", true),
            new("研发团队", "PostgreSQL", "Host=team.example.invalid;Port=5432;Database=RemoteX", false),
            new("测试环境", "MySQL", "Host=test.example.invalid;Port=3306", false, EnumDatabaseStatus.LostConnection, "连接已断开")
        ];
        public object[] Credentials => [
            new { DataSource = SourceConfigs[0], Credential = new Account("日常运维", "demo", "MASK-ME", "") },
            new { DataSource = SourceConfigs[1], Credential = new Account("测试环境", "tester", "", "MASK-ME") }
        ];
        public ICommand CmdAdd { get; } = new NoOpCommand();
        public ICommand CmdEdit { get; } = new NoOpCommand();
        public ICommand CmdDelete { get; } = new NoOpCommand();
        public ICommand CmdRefreshDataSource { get; } = new NoOpCommand();
    }

    private static void RenderSettings(Type service, ThemeConfig theme)
    {
        foreach (var dark in new[] { false, true })
        foreach (var width in new[] { 1000, 600, 300 })
        {
            theme.ColorMode = dark ? "Dark" : "Light";
            void Capture(EnumMainWindowPage category, UserControl page, string suffix = "", Action<SettingsPageView>? verify = null,
                int? fontSize = null, int? height = null)
            {
                if (page.Content == null) throw new InvalidOperationException($"The {category} view was not initialized.");
                if (page is GeneralSettingView)
                    ((CheckBox)page.FindName("CbRequireWindowsPasswordBeforeSensitiveOperation")).IsEnabled = true;
                var shell = new SettingsPageView();
                var presenter = (ContentControl)shell.FindName("SettingsContent");
                BindingOperations.ClearBinding(presenter, Stylet.Xaml.View.ModelProperty);
                shell.DataContext = new SettingsFixture { NavigationPage = category };
                presenter.Content = page;
                Render(shell, category + suffix, width, dark, service, fontSize ?? (width == 600 ? 18 : 13), () =>
                {
                    shell.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    shell.UpdateLayout();
                    if (page.ActualHeight <= 0 || page.ActualWidth <= 0)
                        throw new InvalidOperationException($"The {category} view has no layout.");
                    verify?.Invoke(shell);
                    shell.UpdateLayout();
                    if (LauncherFixture.Descendants<TextBlock>(shell).Any(t => t.Text.Contains("MASK-ME")))
                        throw new InvalidOperationException("Credential rendered in clear text.");
                }, height ?? (width == 300 ? 400 : 620));
            }

            Capture(SettingsGeneral, new GeneralSettingView { DataContext = new GeneralOptions() });
            var general = new GeneralSettingView { DataContext = new GeneralOptions() };
            Capture(SettingsGeneral, general, "-Logs", shell =>
            {
                ((ScrollViewer)general.Content).ScrollToBottom();
                shell.UpdateLayout();
            });
            Capture(SettingsLauncher, new LauncherSettingsFixture().Page);
            // XAML-only views are normally initialized by Stylet's view manager.
            var sources = new DataSourceView();
            sources.InitializeComponent();
            sources.DataContext = new Storage();
            Capture(SettingsData, sources);
            var credentials = new CredentialVaultView();
            credentials.InitializeComponent();
            credentials.DataContext = new Storage();
            Capture(SettingsCredentialVault, credentials);
            if (width == 300)
            {
                var small = new DataSourceView();
                small.InitializeComponent();
                small.DataContext = new Storage();
                Capture(SettingsData, small, "-Minimum", shell =>
                {
                    var list = LauncherFixture.Descendants<ListBox>(small).Single();
                    if (list.ActualHeight < 32) throw new InvalidOperationException("No space left to scroll data sources.");
                }, 20, 260);
            }
            if (width == 1000)
            {
                var empty = new CredentialVaultView();
                empty.InitializeComponent();
                empty.DataContext = new { Credentials = Array.Empty<object>(), CmdAdd = new NoOpCommand() };
                Capture(SettingsCredentialVault, empty, "-Empty");
            }
            Capture(SettingsTheme, new ThemeSettingView { DataContext = new Typography() });
            Capture(SettingsRunners, new ProtocolRunnerSettingsPageView { DataContext = new RunnerFixture() });
            Capture(SettingsGeneral, new GeneralSettingView { DataContext = new GeneralOptions() }, "-Search", shell =>
            {
                var search = (TextBox)shell.FindName("Search");
                search.Text = "MASK-ME";
                var matches = (ListBox)shell.FindName("Matches");
                if (matches.Items.Count != 0) throw new InvalidOperationException("Search must only index the settings catalog.");
                search.Text = "日志";
                if (matches.Items.Count != 2) throw new InvalidOperationException($"Wrong log search count {matches.Items.Count}.");
                shell.UpdateLayout();
                var result = LauncherFixture.Descendants<Button>(matches).First();
                if (result.ActualWidth < matches.ActualWidth - 12)
                    throw new InvalidOperationException($"Search result uses {result.ActualWidth} of {matches.ActualWidth} DIP.");
            });
        }
    }
}
