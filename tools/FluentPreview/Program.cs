using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Collections.ObjectModel;
using System.Xml.Linq;
using _1RM;
using _1RM.Service;
using _1RM.View;
using _1RM.Model.Protocol;
using _1RM.Model.ProtocolRunner;
using _1RM.Model.Protocol.FileTransmit.Transmitters;
using _1RM.View.Editor.Forms.Argument;

partial class Program
{
    public sealed class NoOpCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => throw new InvalidOperationException("The render fixture must not execute commands.");
    }
    public class DialogFixture
    {
        public string Title { get; set; } = "本地样例";
        public string DisplayName => "RemoteX · 本地样例";
        public string Text => string.Concat(Enumerable.Repeat("这是一段用于检查自动换行与滚动的模拟提示，不执行实际操作。", 24));
        public string ValidateMessage => "模拟校验提示：请检查输入。";
        public string Response { get; set; } = "demo";
        public string UserName { get; set; } = "demo-user";
        public string Password { get; set; } = "";
        public string PrivateKey { get; set; } = "";
        public bool CanUsePrivateKeyForConnect { get; set; } = true;
        public bool CanRememberInfo { get; set; } = true;
        public bool UsePrivateKeyForConnect { get; set; }
        public bool IsRememberInfo { get; set; }
        public MessageBoxImage Icon => MessageBoxImage.Information;
        public FlowDirection FlowDirection => FlowDirection.LeftToRight;
        public TextAlignment TextAlignment => TextAlignment.Left;
        public object[] ButtonList => new object[] { new { Label = "确定", Value = MessageBoxResult.OK }, new { Label = "取消", Value = MessageBoxResult.Cancel } };
        public ICommand CmdSave { get; } = new NoOpCommand();
        public ICommand CmdCancel { get; } = new NoOpCommand();
        public ICommand CmdQuit { get; } = new NoOpCommand();
    }
    public class RunnerFixture
    {
        public string[] Protocols { get; } = { "VNC", "SSH", "Telnet", "Serial", "SFTP", "FTP" };
        public string SelectedProtocol { get; set; }
        public Runner[] Runners { get; }
        public Runner SelectedRunner { get; set; }

        public RunnerFixture(ExternalRunner? runner = null)
        {
            SelectedRunner = runner ?? (Runner)new _1RM.Model.ProtocolRunner.Default.InternalDefaultRunner("FTP") { Name = "Built-in FTP" };
            SelectedProtocol = SelectedRunner.OwnerProtocolName;
            Runners = [SelectedRunner];
        }
    }

    public class QuickFixture
    {
        public string Filter { get; set; } = "";
        public int SelectedIndex { get; set; } = 0;
        public object[] Protocols { get; } = new object[] { new { Protocol = "RDP" }, new { Protocol = "SSH" } };
        public object? SelectedProtocol { get; set; }
        public ObservableCollection<_1RM.View.Launcher.QuickConnectionItem> ConnectHistory { get; } = new ObservableCollection<_1RM.View.Launcher.QuickConnectionItem>();
    }
    public class CardFixture
    {
        public bool IsSelected { get; set; }
        public string DisplayName => "研发测试连接（模拟）";
        public object Server { get; } = new {
            DisplayName = "研发测试连接（模拟）", ProtocolDisplayName = "RDP", SubTitle = "demo.example.invalid:3389",
            ColorHex = "#0078D4", IconImg = new BitmapImage(new Uri("pack://application:,,,/RemoteX;component/Resources/Image/Logo/logo64.png"))
        };
        public object DataSource { get; } = new { Status = _1RM.Service.DataSource.DAO.EnumDatabaseStatus.OK };
    }
    public class TreeFixtureNode
    {
        public string Name { get; set; } = "模拟目录";
        public bool IsFolder { get; set; }
        public bool IsRootFolder { get; set; }
        public bool IsSelected { get; set; }
        public bool IsCheckboxSelected { get; set; }
        public bool IsExpanded { get; set; } = true;
        public CardFixture Server { get; } = new CardFixture();
        public ObservableCollection<TreeFixtureNode> Children { get; } = new();
    }
    public class SettingsFixture
    {
        public EnumMainWindowPage NavigationPage { get; set; } = EnumMainWindowPage.SettingsGeneral;
        public EnumMainWindowPage CurrentPage => NavigationPage;
        public object? SelectedViewModel { get; set; }
        public ICommand CmdSaveAndGoBack { get; } = new NoOpCommand();
    }
    public class AppearanceFixture
    {
        public string FluentTheme { get; set; } = "System";
    }
    public class EditorFixture
    {
        public _1RM.Model.Protocol.Base.ProtocolBase? Server { get; init; }
        public ObservableCollection<string> Runners { get; } = new();
        public object[] ProtocolList { get; } = new[] { "RDP", "RemoteApp", "VNC", "SSH", "Telnet", "Serial", "SFTP", "FTP", "APP" }
            .Select(name => (object)new { ProtocolDisplayName = name, HelpUrl = name == "RemoteApp" || name == "APP" ? "https://example.invalid/help" : "" }).ToArray();
        public object? SelectedProtocol { get; set; }
        public bool IsBuckEdit => false;
        public EditorFixture() { SelectedProtocol = ProtocolList[0]; }
    }
    public class AboutFixture
    {
        public string CurrentVersion { get; set; } = "1.0.16";
        public string CurrentVersionDate { get; set; } = "Local preview";
        public string RepositoryUrl { get; set; } = "https://github.com/aiclu/RemoteX";
        public string NewVersion { get; set; } = "1.0.16（演示）";
        public bool IsUpdatePanelVisible { get; set; } = true;
        public string UpdateStatus { get; set; } = "测试更新状态：仅展示，不检查或下载更新。";
        public bool UpdateFailed { get; set; } = true;
        public double UpdateProgress { get; set; }
    }
    static readonly string Root = FindRoot();
    static readonly string AppDir = Environment.GetEnvironmentVariable("REMOTEX_PREVIEW_APP_DIR") ?? Path.Combine(Root, "Ui", "bin", "FluentDialogsTest");
    static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RemoteX.sln"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Run this fixture from a RemoteX checkout.");
    }
    [STAThread] static void Main()
    {
        AssemblyLoadContext.Default.Resolving += (_, name) => {
            var path = Path.Combine(AppDir, name.Name + ".dll");
            return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
        };
        Run();
    }
    [MethodImpl(MethodImplOptions.NoInlining)] static void Run()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        // Compiled dialog templates use Stylet's model presenter for transient overlays.
        app.Resources[Stylet.Xaml.View.ViewManagerResourceKey] = new Stylet.ViewManager(new Stylet.ViewManagerConfig {
            ViewFactory = _ => new ContentControl(), ViewAssemblies = [typeof(Program).Assembly]
        });
        // Exercise the same all-language loading path as startup, not just the rendered language.
        var languages = new LanguageService(app.Resources);
        if (languages.Resources.Count != LanguagesResources.Files.Length)
            throw new InvalidOperationException("Not all bundled languages loaded.");
        Console.WriteLine($"Startup language resources loaded: {languages.Resources.Count}");
        foreach (var resource in new[] {
            "Shawn.Utils.WpfResources;component/Converter/Converter.xaml",
            "Shawn.Utils.WpfResources;component/Theme/Basic/Default.xaml",
            "Shawn.Utils.WpfResources;component/Theme/DefaultTheme.xaml",
            "RemoteX;component/Resources/Converter/Converter.xaml",
            "RemoteX;component/Resources/Theme/Markdown.xaml",
            "RemoteX;component/Resources/Icons/SVG.xaml",
            "RemoteX;component/Resources/Languages/zh-cn.xaml" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/" + resource) });
        var document = XDocument.Load(Root + @"\Ui\App.xaml");
        var dictionary = document.Descendants().First(x => x.Name.LocalName == "ResourceDictionary" && !x.HasAttributes);
        foreach (var ns in document.Root!.Attributes().Where(x => x.IsNamespaceDeclaration)) dictionary.SetAttributeValue(ns.Name, ns.Value);
        app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(dictionary.ToString()));
        var cfg = (Configuration)RuntimeHelpers.GetUninitializedObject(typeof(Configuration));
        cfg.Theme = new ThemeConfig();
        cfg.General = new GeneralConfig();
        var config = (ConfigurationService)RuntimeHelpers.GetUninitializedObject(typeof(ConfigurationService));
        typeof(ConfigurationService).GetField("_cfg", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(config, cfg);
        var type = typeof(FluentPage).Assembly.GetType("_1RM.Service.FluentAppearanceService")!;
        var appearance = Activator.CreateInstance(type, config)!;
        IoC.GetByType = (t, key) => t == type ? appearance : t == typeof(ConfigurationService) ? config : null;
        var forms = Environment.GetCommandLineArgs().Contains("--forms");
        if (Environment.GetCommandLineArgs().Contains("--settings"))
        {
            languages.SetLanguage("zh-cn");
            RenderSettings(type, cfg.Theme);
            ((IDisposable)appearance).Dispose();
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--arguments"))
        {
            _1RM.Utils.UnSafeStringEncipher.Init("RemoteX.UnitTests.NonProduction");
            IoC.GetByType = (t, key) => t == type ? appearance : t == typeof(ConfigurationService) ? config
                : t == typeof(Shawn.Utils.Interface.ILanguageService) ? languages : null;
            languages.SetLanguage("zh-cn");
            foreach (var dark in new[] { false, true })
            {
                cfg.Theme.ColorMode = dark ? "Dark" : "Light";
                RenderArguments(800, dark, type);
                RenderArguments(360, dark, type);
            }
            ((IDisposable)appearance).Dispose();
            return;
        }
        if (forms || Environment.GetCommandLineArgs().Contains("--editor"))
        {
            IoC.GetByType = (t, key) => t == type ? appearance : t == typeof(ConfigurationService) ? config
                : t == typeof(Shawn.Utils.Interface.ILanguageService) ? languages : null;
            languages.SetLanguage("zh-cn");
            if (forms)
            {
                foreach (var dark in new[] { false, true })
                {
                    cfg.Theme.ColorMode = dark ? "Dark" : "Light";
                    RenderForms(dark, type);
                }
                return;
            }
            foreach (var dark in new[] { false, true })
            foreach (var width in new[] { 800, 720, 480, 320 })
            {
                cfg.Theme.ColorMode = dark ? "Dark" : "Light";
                RenderEditor(width, dark, type);
            }
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--credential-dialog"))
        {
            // Validation uses the same language resources as the fields, without a real vault.
            IoC.GetByType = (t, key) => t == type ? appearance : t == typeof(ConfigurationService) ? config
                : t == typeof(Shawn.Utils.Interface.ILanguageService) ? languages : null;
            languages.SetLanguage("zh-cn");
            foreach (var dark in new[] { false, true })
            foreach (var scenario in new[] { "Password", "Required", "PrivateKey", "Alternative", "Narrow", "LargeFont" })
            {
                using var fixture = new RemoteX.UiTesting.CredentialDialogFixture(showHost: scenario == "Alternative");
                if (scenario == "Required") fixture.Data.Name = fixture.Data.UserName = fixture.Data.Password = "";
                if (scenario == "PrivateKey") { fixture.Data.IsUsePrivateKey = true; fixture.Data.PrivateKeyPath = @"C:\synthetic\demo-key.ppk"; }
                var width = scenario == "Narrow" ? 300 : 560;
                fixture.Prepare(width, scenario == "LargeFont" || scenario == "Narrow" ? 20 : 13,
                    dark, bodyMaxHeight: scenario == "Narrow" ? 300 : 800);
                foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                {
                    var bitmap = new RenderTargetBitmap((int)Math.Ceiling(fixture.View.ActualWidth * scale), (int)Math.Ceiling(fixture.View.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                    bitmap.Render(fixture.View);
                    var directory = Path.Combine(AppDir, "screenshots"); Directory.CreateDirectory(directory);
                    using var file = File.Create(Path.Combine(directory, $"CredentialDialog-{scenario}-{(dark ? "Dark" : "Light")}-{scale * 100:0}.png"));
                    var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); encoder.Save(file);
                }
                Console.WriteLine($"Rendered compiled credential dialog {scenario}, dark={dark}, {fixture.View.ActualWidth}x{fixture.View.ActualHeight}");
            }
            ((IDisposable)appearance).Dispose(); return;
        }
        if (Environment.GetCommandLineArgs().Contains("--credentials"))
        {
            foreach (var dark in new[] { false, true })
            foreach (var scenario in new[] { "Password", "Vault", "PrivateKey", "Narrow", "LargeFont", "LongLabels" })
            {
                using var fixture = new RemoteX.UiTesting.CredentialFixture();
                fixture.Data.ShowPrivateKeyInput = scenario == "PrivateKey" || scenario == "Narrow";
                fixture.Data.IsUsePrivateKey = fixture.Data.ShowPrivateKeyInput;
                if (scenario == "Vault") fixture.Data.SelectedCredential = fixture.Data.Credentials[0];
                if (scenario == "LongLabels") fixture.Data.StrBtnUseCredentialsVault = "Credentials vault with a long translated label";
                var width = scenario == "Narrow" || scenario == "LongLabels" ? 300 : 800;
                var font = scenario == "LargeFont" || scenario == "Narrow" ? 20 : 13;
                fixture.Prepare(width, font, dark);
                Render(fixture.View, "Credentials-" + scenario, width, dark, type, font,
                    heightOverride: (int)Math.Ceiling(fixture.View.DesiredSize.Height));
            }
            foreach (var dark in new[] { false, true })
            {
                var compiled = (UserControl)Application.LoadComponent(new Uri("/RemoteX;component/View/Editor/Forms/Utils/CredentialView.xaml", UriKind.Relative));
                compiled.DataContext = new RemoteX.UiTesting.CredentialFixture.Model();
                Render(compiled, "Credentials-Compiled", 800, dark, type, beforeCapture: () => {
                    var panel = (Border)compiled.FindName("CredentialPanel");
                    if (!double.IsNaN(panel.Width) || panel.BorderThickness != new Thickness(1))
                        throw new InvalidOperationException("Compiled credential panel did not apply Fluent styling.");
                }, heightOverride: 280);
            }
            ((IDisposable)appearance).Dispose(); return;
        }
        if (Environment.GetCommandLineArgs().Contains("--connection-info"))
        {
            IoC.GetByType = (t, key) => t == type ? appearance : t == typeof(ConfigurationService) ? config
                : t == typeof(Shawn.Utils.Interface.ILanguageService) ? languages : null;
            languages.SetLanguage("zh-cn");
            static _1RM.View.Host.ConnectionInfoSection Section(string title, params (string Label, string Value)[] rows)
                => new(title, rows.Select(row => new _1RM.View.Host.ConnectionInfoRow(row.Label, row.Value)));
            foreach (var dark in new[] { false, true })
            foreach (var width in new[] { 620, 440 })
            {
                cfg.Theme.ColorMode = dark ? "Dark" : "Light";
                var window = new _1RM.View.Host.ConnectionInfoView();
                var view = (FrameworkElement)window.Content;
                window.Content = null;
                view.Resources.MergedDictionaries.Add(window.Resources);
                view.DataContext = new _1RM.View.Host.ConnectionInfoViewModel(new _1RM.View.Host.ConnectionInfoSnapshot(
                    "连接信息 - demo.example.org", "连接状态: 已连接", DateTimeOffset.UnixEpoch, new[] {
                        Section("会话详情", ("时间 (UTC)", "2026-09-18 08:30:00"), ("活动 ID", "不可用"),
                            ("协议", "SSH"), ("连接状态", "已连接"), ("会话 ID", "RemoteX_Debug_SSH_01ABCDEFGHIJKLMN0123456789XYZ_1789718400"),
                            ("地址", "demo.example.org"), ("端口", "22"), ("用户名", "demo")),
                        Section("客户端详细信息", ("客户端版本", "RemoteX Debug"), ("本地操作系统", "Microsoft Windows NT 10.0.26200.0 (x64)")),
                        Section("网络详细信息", ("传输协议", "不可用"), ("往返时间", "不可用"), ("可用带宽", "不可用"), ("帧率", "不可用")),
                        Section("远程计算机详细信息", ("远程会话类型", "SSH"), ("网络名称", "不可用"), ("远程计算机", "demo.example.org"))
                    }));
                Render(view, "ConnectionInfo", width, dark, type, width == 620 ? 13 : 18, () =>
                {
                    var groups = RemoteX.UiTesting.LauncherFixture.Descendants<Expander>(view).ToArray();
                    if (!groups.Select(group => group.IsExpanded).SequenceEqual(new[] { true, true, false, true }))
                        throw new InvalidOperationException("Unexpected connection info expansion " + string.Join(",", groups.Select(g => g.IsExpanded)) + IoC.Translate("Unavailable"));
                    groups[2].IsExpanded = true;
                    view.UpdateLayout();
                    groups[2].IsExpanded = false;
                }, heightOverride: width == 620 ? 730 : 560);
            }
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--files"))
        {
            var localType = typeof(_1RM.Service.Locality.LocalityService);
            var local = RuntimeHelpers.GetUninitializedObject(localType);
            var settings = localType.GetField("_localitySettings", BindingFlags.Instance | BindingFlags.NonPublic)!;
            settings.SetValue(local, Activator.CreateInstance(settings.FieldType));
            var settingsPage = RuntimeHelpers.GetUninitializedObject(typeof(_1RM.View.Settings.SettingsPageViewModel));
            IoC.GetByType = (t, key) => t == settingsPage.GetType() ? settingsPage : t == localType ? local : t == type ? appearance :
                t == typeof(ConfigurationService) ? config : t == typeof(Shawn.Utils.Interface.ILanguageService) ? languages : null;
            languages.SetLanguage("zh-cn");
            foreach (var dark in new[] { false, true })
            foreach (var width in new[] { 800, 490 })
            {
                var page = _1RM.View.Host.ProtocolHosts.FileTransmitHost.Create(new SFTP());
                if (width == 800)
                {
                    cfg.Theme.ColorMode = dark ? "Dark" : "Light";
                    var dialog = new _1RM.View.Utils.MessageBoxPageView();
                    dialog.InitializeComponent();
                    var message = new _1RM.View.Utils.MessageBoxPageViewModel();
                    message.Setup("确认要删除吗？", "删除", MessageBoxButton.YesNo, MessageBoxImage.Question,
                        buttonLabels: new System.Collections.Generic.Dictionary<MessageBoxResult, string> {
                            [MessageBoxResult.Yes] = "删除", [MessageBoxResult.No] = "取消" });
                    dialog.DataContext = message;
                    var session = new ContextMenu { Style = (Style)page.FindResource("SessionMenu"),
                        ItemsSource = page.MenuItems, HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Top, MinWidth = 190 };
                    var sample = new Grid { Margin = new Thickness(12) };
                    type.GetMethod("ApplyPalette", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { session.Resources, dark, false });
                    type.GetMethod("ApplyAliases", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { session.Resources });
                    session.Measure(new Size(220, 400));
                    session.Arrange(new Rect(session.DesiredSize));
                    session.UpdateLayout();
                    sample.Children.Add(new Border { Width = session.ActualWidth, Height = session.ActualHeight,
                        Background = new VisualBrush(session), HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Top });
                    dialog.HorizontalAlignment = HorizontalAlignment.Right;
                    dialog.VerticalAlignment = VerticalAlignment.Center;
                    sample.Children.Add(dialog);
                    Render(sample, "SessionActions", 540, dark, type, beforeCapture: () =>
                    {
                        if (dialog.ActualHeight > 170 || session.ActualHeight < 100)
                            throw new InvalidOperationException("Unexpected session action layout.");
                    }, heightOverride: 430);
                }
                var vm = (_1RM.View.Host.ProtocolHosts.VmFileTransmitHost)page.DataContext;
                vm.CurrentPathEdit = "/tmp";
                foreach (var name in new[] { "archive", "NutClient-ESXi-2.8.5-2.zip", "deployment-notes.txt", "server-config.json" })
                    vm.RemoteItems.Add(new RemoteItem {
                        Name = name, FullName = "/tmp/" + name, IsDirectory = name == "archive",
                        Icon = name == "archive" ? TransmitItemIconCache.GetDictIcon() : TransmitItemIconCache.GetFileIcon(Path.GetExtension(name)),
                        IsSelected = name.EndsWith(".zip"),
                        LastUpdate = new DateTime(2026, 9, 18, 14, 30, 10), ByteSize = name.EndsWith(".zip") ? 904192UL : 1250UL
                    });
                var tasks = (ListView)page.FindName("ListViewTransmitTasks");
                tasks.Visibility = Visibility.Visible;
                tasks.ItemsSource = new[] { new { TransmitItemNames = "NutClient-ESXi-2.8.5-2.zip",
                    TransmitItemSrcDirectoryPath = @"D:\Downloads", TransmitItemDstDirectoryPath = "/tmp",
                    TransmittedPercentage = 72, TransmitSpeed = "2.5 MB/s", TimeRemaining = "1s" } };
                Render(page, "Files", width, dark, type, beforeCapture: () =>
                {
                    var list = (ListView)page.FindName("TvFileList");
                    var columns = ((GridView)list.View).Columns;
                    if (columns[0].Width < 156 || (width == 800 && columns[0].Width < 320))
                        throw new InvalidOperationException("File name column did not fit the viewport.");
                    var menu = new ContextMenu { Style = (Style)page.FindResource("SessionMenu") };
                    var format = new MenuItem { Header = IoC.Translate("file_transmit_host_datetime_format") };
                    format.Items.Add(new MenuItem { Header = "yyyy-MM-dd", IsChecked = true });
                    menu.Items.Add(format);
                    menu.Measure(new Size(400, 400));
                    format.ApplyTemplate();
                    if (!Equals(format.Header, "日期和时间格式") || format.Template.FindName("Arrow", format) is not FrameworkElement { Visibility: Visibility.Visible })
                        throw new InvalidOperationException("Missing date submenu.");
                }, heightOverride: 360);
            }
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--runners"))
        {
            foreach (var dark in new[] { false, true })
            foreach (var width in new[] { 760, 380 })
            {
                var page = new _1RM.View.Settings.ProtocolConfig.ProtocolRunnerSettingsPageView { DataContext = new RunnerFixture() };
                Render(page, "Protocol-Runners", width, dark, type, heightOverride: 400);
                foreach (var ssh in new[] { false, true })
                {
                    ExternalRunner runner = ssh
                        ? new ExternalRunnerForSSH("SSH demo", "SSH") { ArgumentsForPrivateKey = "-i %1RM_PRIVATE_KEY_PATH%" }
                        : new ExternalRunner("FTP demo", "FTP");
                    runner.Arguments = "%1RM_HOSTNAME%";
                    runner.MarcoNames.Add("%1RM_HOSTNAME%");
                    runner.EnvironmentVariables.Add(new("HOST", "%1RM_HOSTNAME%"));
                    runner.SpecialCharacters.Add(new("@", "%40"));
                    var form = new _1RM.View.Settings.ProtocolConfig.ProtocolRunnerSettingsPageView
                        { DataContext = new RunnerFixture(runner) };
                    Render(form, $"Protocol-External-{runner.OwnerProtocolName}", width, dark, type, beforeCapture: () =>
                    {
                        var combo = RemoteX.UiTesting.SessionHeaderFixture.Descendants<_1RM.Controls.AutoCompleteComboBox>(form).Single();
                        if (combo.Selections != runner.MarcoNames)
                            throw new InvalidOperationException("Missing external runner macros.");
                    }, heightOverride: width == 760 ? 720 : 960);
                }
            }
            ((IDisposable)appearance).Dispose(); return;
        }
        if (Environment.GetCommandLineArgs().Contains("--launcher"))
        {
            using var watchdog = new System.Threading.Timer(_ => Environment.Exit(2), null, 60000, System.Threading.Timeout.Infinite);
            foreach (var dark in new[] { false, true })
            foreach (var scenario in new[] { "Results", "Actions", "Quick", "Note", "NoteEdit", "Filters", "Narrow", "Empty", "HiddenAccounts", "LargeFont", "SmallFont", "Highlight" })
            {
                using var fixture = new RemoteX.UiTesting.LauncherFixture(scenario == "Empty" ? 0 : 16);
                if (scenario == "Filters")
                {
                    fixture.Model.TagFilters.Add(_1RM.Model.TagFilter.Create("研发环境 · very-long-tag", _1RM.Model.TagFilter.FilterType.Included));
                    fixture.Model.TagFilters.Add(_1RM.Model.TagFilter.Create("排除生产", _1RM.Model.TagFilter.FilterType.Excluded));
                    fixture.Model.Filter = "#研发环境 #-生产";
                }
                fixture.Model.ShowCredentials = scenario != "HiddenAccounts";
                if (scenario == "Highlight") foreach (var row in fixture.Model.VmServerList)
                    row.LauncherMainTitleViewModel.HighLight(row.DisplayName.Select((_, i) => i < 2).ToList());
                fixture.Appearance(dark);
                fixture.Prepare(scenario == "LargeFont" ? 20 : scenario == "SmallFont" ? 10 : 13,
                    scenario == "Narrow" ? 320 : 1920, scenario == "Narrow" ? 400 : 1080,
                    scenario.ToLowerInvariant(), scenario.StartsWith("Note"));
                if (scenario == "NoteEdit")
                {
                    ((FrameworkElement)fixture.Note.FindName("MarkdownViewer")).Visibility = Visibility.Collapsed;
                    ((Grid)fixture.Note.FindName("GridEditor")).Visibility = Visibility.Visible;
                    ((TextBox)fixture.Note.FindName("TbMarkdown")).Text = "# 模拟编辑\n\n仅展示编辑样式，不保存备注。";
                    fixture.Layout();
                }
                foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                {
                    var bitmap = new RenderTargetBitmap((int)Math.Ceiling(fixture.View.ActualWidth * scale), (int)Math.Ceiling(fixture.View.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                    bitmap.Render(fixture.View);
                    var directory = Path.Combine(AppDir, "screenshots"); Directory.CreateDirectory(directory);
                    using var file = File.Create(Path.Combine(directory, $"Launcher-{scenario}-{(dark ? "Dark" : "Light")}-{scale * 100:0}.png"));
                    var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); encoder.Save(file);
                }
                Console.WriteLine($"Rendered actual launcher {scenario}, dark={dark}, {fixture.View.ActualWidth}x{fixture.View.ActualHeight}");
            }
            // Also load compiled controls with their real namespace/ancestor bindings. The loose
            // fixture deliberately removes event hookups, so this catches BAML-only regressions.
            foreach (var dark in new[] { false, true })
            {
                using var fixture = new RemoteX.UiTesting.LauncherFixture();
                var results = new _1RM.View.Launcher.ServerSelectionsView();
                ((ListBox)results.FindName("ListBoxSelections")).ItemTemplate = (DataTemplate)results.Resources[new DataTemplateKey(typeof(ProtocolBaseViewModel))];
                results.DataContext = fixture.Model;
                Render(results, "Launcher-CompiledResults", 400, dark, type, 13, () => {
                    var title = RemoteX.UiTesting.LauncherFixture.Descendants<_1RM.View.Launcher.LauncherHighlightedText>(results).First(x => x.Name == "ResultTitle");
                    if (title.FontSize != 13 || title.FontWeight != FontWeights.SemiBold) throw new InvalidOperationException("Compiled launcher title style did not apply.");
                    fixture.Model.ShowCredentials = false; fixture.Model.Refresh(); RemoteX.UiTesting.LauncherFixture.Drain();
                    foreach (var subtitle in RemoteX.UiTesting.LauncherFixture.Descendants<_1RM.View.Launcher.LauncherHighlightedText>(results).Where(x => x.Name == "ResultSubtitle"))
                        if (subtitle.Title != null || subtitle.ToolTip != null) throw new InvalidOperationException("Hidden account exposed by compiled bindings.");
                    fixture.Model.ShowCredentials = true; fixture.Model.Refresh();
                }, 414);
                var quick = new _1RM.View.Launcher.QuickConnectionView();
                quick.DataContext = fixture.QuickData;
                Render(quick, "Launcher-CompiledQuick", 400, dark, type, 13, heightOverride: 414);
            }
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--session-tabs"))
        {
            using var watchdog = new System.Threading.Timer(_ => Environment.Exit(2), null, 30000, System.Threading.Timeout.Infinite);
            foreach (var dark in new[] { false, true })
            foreach (var width in new[] { 1000, 600 })
            {
                cfg.Theme.ColorMode = dark ? "Dark" : "Light";
                RenderSessionHeader(width, dark, type);
            }
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--home"))
        {
            using var watchdog = new System.Threading.Timer(_ => Environment.Exit(2), null, 60000, System.Threading.Timeout.Infinite);
            foreach (var dark in new[] { false, true })
            foreach (var width in new[] { 1120, 800, 600, 300 })
            {
                cfg.Theme.ColorMode = dark ? "Dark" : "Light";
                var fixture = new RemoteX.UiTesting.HomeFixture();
                Render(fixture.View, "Home", width, dark, type, width == 600 ? 20 : 13, () =>
                {
                    fixture.Prepare(width, dark, type); fixture.CheckGeometry(width);
                    if (width == 1120) { fixture.CheckSelectionAndCommands(); fixture.CheckFullResize(width, dark, type); fixture.Prepare(width, dark, type); }
                }, 610);
                if (width == 300 || width == 800)
                {
                    var tags = new RemoteX.UiTesting.HomeFixture();
                    Render(tags.View, "Home-TagOverlay", width, dark, type, 13, () =>
                    {
                        tags.Prepare(width, dark, type);
                        tags.CheckTagOverlay();
                    }, 500);
                }
                if (width != 800) continue;
                var states = new RemoteX.UiTesting.HomeFixture();
                states.ActiveServerViewModel.VmServerList[0].DataSource.IsWritable = false;
                states.ActiveServerViewModel.VmServerList[0].DataSource.DataSourceName = "只读数据源 · 很长的名称用于检查省略和提示";
                states.ActiveServerViewModel.VmServerList[5].DataSource.Status = _1RM.Service.DataSource.DAO.EnumDatabaseStatus.LostConnection;
                states.ActiveServerViewModel.VmServerList[5].DataSource.ReconnectInfo = "模拟错误：无法访问数据源，请检查网络连接。长文本自动换行。";
                states.ActiveServerViewModel.VmServerList.Add(new() { DataSource = new() { DataSourceName = "空数据源" }, IsVisible = false });
                Render(states.View, "Home-States", width, dark, type, 20, () => states.Prepare(width, dark, type), 610);
                var single = new RemoteX.UiTesting.HomeFixture(); single.ActiveServerViewModel.Collection.GroupDescriptions.Clear();
                Render(single.View, "Home-Ungrouped", width, dark, type, 13, () => single.Prepare(width, dark, type), 610);
                var collapsed = new RemoteX.UiTesting.HomeFixture();
                foreach (var row in collapsed.ActiveServerViewModel.VmServerList) row.GroupedIsExpanded = false;
                Render(collapsed.View, "Home-Collapsed", width, dark, type, 13, () => { collapsed.Prepare(width, dark, type); collapsed.CheckGeometry(width); }, 610);
                foreach (var longWidth in new[] { 1000, 300 })
                {
                    var longLabels = new RemoteX.UiTesting.HomeFixture(); longLabels.UseLongLabels();
                    Render(longLabels.View, "Home-LongLabels", longWidth, dark, type, 24, () => { longLabels.Prepare(longWidth, dark, type); longLabels.CheckGeometry(longWidth); }, 720);
                }
            }
            var interactions = new RemoteX.UiTesting.SourceGroupFixture(realRows: true);
            FluentWorkspace.SetIsCompactList(interactions.Page, true);
            interactions.CheckInteractions();
            var large = new RemoteX.UiTesting.SourceGroupFixture(true, 600, realRows: true);
            FluentWorkspace.SetIsCompactList(large.Page, true);
            large.CheckVirtualization();
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--launcher-settings"))
        {
            using var watchdog = new System.Threading.Timer(_ => Environment.Exit(2), null, 30000, System.Threading.Timeout.Infinite);
            foreach (var dark in new[] { false, true })
            foreach (var width in new[] { 1000, 600 })
            {
                cfg.Theme.ColorMode = dark ? "Dark" : "Light";
                var fixture = new RemoteX.UiTesting.LauncherSettingsFixture();
                var settings = new _1RM.View.Settings.SettingsPageView();
                var presenter = (ContentControl)settings.FindName("SettingsContent");
                BindingOperations.ClearBinding(presenter, Stylet.Xaml.View.ModelProperty);
                settings.DataContext = new SettingsFixture { NavigationPage = EnumMainWindowPage.SettingsLauncher };
                presenter.Content = fixture.Page;
                foreach (var bottom in new[] { false, true })
                    Render(settings, bottom ? "Settings-Launcher-Bottom" : "Settings-Launcher-Top", width, dark, type,
                        width == 600 ? 20 : 13, () => fixture.CheckScrolling(bottom), 480);
            }
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--tag-management"))
        {
            using var watchdog = new System.Threading.Timer(_ => Environment.Exit(2), null, 30000, System.Threading.Timeout.Infinite);
            foreach (var dark in new[] { false, true })
            foreach (var width in new[] { 800, 420 })
            {
                cfg.Theme.ColorMode = dark ? "Dark" : "Light";
                var fixture = new RemoteX.UiTesting.SourceGroupFixture(true);
                FluentWorkspace.SetIsCompactList(fixture.Page, true);
                fixture.ShowTagManagement();
                Render(fixture.Page, "TagManagement", width, dark, type);
                fixture.CheckTagManagementTransitions();
            }
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--source-groups"))
        {
            // Independent watchdog also bounds any accidental virtualization/layout loop.
            using var watchdog = new System.Threading.Timer(_ => Environment.Exit(2), null, 45000, System.Threading.Timeout.Infinite);
            foreach (var dark in new[] { false, true })
            foreach (var width in new[] { 800, 420 })
            {
                cfg.Theme.ColorMode = dark ? "Dark" : "Light";
                foreach (var expanded in new[] { false, true })
                {
                    var fixture = new RemoteX.UiTesting.SourceGroupFixture(expanded);
                    FluentWorkspace.SetIsCompactList(fixture.Page, true);
                    Render(fixture.Page, expanded ? "Sources-Expanded" : "Sources-Collapsed", width, dark, type, width == 420 ? 20 : 13);
                    foreach (var expander in RemoteX.UiTesting.SourceGroupFixture.Descendants(fixture.Page).OfType<Expander>())
                        Console.WriteLine($"Source={expander.DataContext} expanded={expander.IsExpanded} validation={Validation.GetHasError(expander)} size={expander.ActualWidth}x{expander.ActualHeight}");
                }
                var states = new RemoteX.UiTesting.SourceGroupFixture();
                states.VmServerList[0].DataSource.IsWritable = false;
                states.VmServerList[0].DataSource.DataSourceName = "只读数据源 · 很长的名称用于检查截断与完整提示";
                states.VmServerList[3].DataSource.Status = _1RM.Service.DataSource.DAO.EnumDatabaseStatus.LostConnection;
                states.VmServerList[3].DataSource.ReconnectInfo = "模拟重连信息：暂时无法访问数据源，请检查网络连接。较长说明应当换行，不挤占其他操作按钮。";
                states.VmServerList.Add(new RemoteX.UiTesting.SourceGroupFixture.Row { DataSource = new() { DataSourceName = "空数据源（模拟占位）" }, IsVisible = false, GroupedIsExpanded = true });
                FluentWorkspace.SetIsCompactList(states.Page, true);
                Render(states.Page, "Sources-States", width, dark, type, width == 420 ? 24 : 13);
                var cardGroups = new RemoteX.UiTesting.SourceGroupFixture(true, 4, true);
                Render(cardGroups.Page, "Sources-CardView", width, dark, type);
            }
            var interactions = new RemoteX.UiTesting.SourceGroupFixture();
            FluentWorkspace.SetIsCompactList(interactions.Page, true);
            interactions.CheckInteractions();
            var large = new RemoteX.UiTesting.SourceGroupFixture(true, 600);
            FluentWorkspace.SetIsCompactList(large.Page, true);
            large.CheckVirtualization();
            var largeCards = new RemoteX.UiTesting.SourceGroupFixture(true, 600, true);
            largeCards.CheckVirtualization();
            return;
        }
        foreach (var dark in new[] { false, true })
        foreach (var width in new[] { 1000, 600 })
        {
            cfg.Theme.ColorMode = dark ? "Dark" : "Light";
            RenderAboutNavigation(dark, width < 720, type);
            RenderNavigationAlignment(dark, width < 720, type);
            RenderSidebarTags(dark, width < 720 ? 140 : 176, type);
            RenderSessionHeader(width, dark, type);
            var cards = new WrapPanel();
            for (var i = 0; i < 8; i++) cards.Children.Add(new _1RM.Controls.ServerCardItem {
                DataContext = new CardFixture { IsSelected = i == 0 }, Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Top });
            Render(cards, "Cards", width, dark, type, width == 600 ? 18 : 13);
            var tree = new _1RM.View.ServerView.Tree.ServerTreeView();
            var rootNode = new TreeFixtureNode { IsFolder = true, IsRootFolder = true, Name = "本地渲染数据源" };
            var folderNode = new TreeFixtureNode { IsFolder = true, Name = "研发环境" };
            for (var i = 0; i < 8; i++) folderNode.Children.Add(new TreeFixtureNode { IsSelected = i == 0, IsCheckboxSelected = i == 1 });
            rootNode.Children.Add(folderNode);
            tree.DataContext = new { RootNodes = new[] { rootNode } };
            Render(tree, "Tree", width, dark, type, width == 600 ? 18 : 13);
            var settings = new _1RM.View.Settings.SettingsPageView();
            var presenter = (ContentControl)settings.FindName("SettingsContent");
            BindingOperations.ClearBinding(presenter, Stylet.Xaml.View.ModelProperty);
            settings.DataContext = new SettingsFixture();
            presenter.Content = new _1RM.View.Settings.General.GeneralSettingView();
            Render(settings, "Settings", width, dark, type);
            if (width == 600) Render(settings, "Settings-LargeFont", width, dark, type, 18);
            var general = new _1RM.View.Settings.General.GeneralSettingView();
            general.InitializeComponent();
            Render(general, "General", width, dark, type);
            var editor = new _1RM.View.Editor.ServerEditorPageView();
            editor.InitializeComponent();
            editor.DataContext = new EditorFixture();
            Render(editor, "Editor", width, dark, type);
            if (width == 600) Render(editor, "Editor-LargeFont", width, dark, type, 18);
            var header = (FrameworkElement)editor.FindName("ProtocolHeader");
            var body = (FrameworkElement)editor.FindName("ScrollViewerMain");
            if (body.TranslatePoint(new Point(), editor).Y < header.TranslatePoint(new Point(0, header.ActualHeight), editor).Y)
                throw new InvalidOperationException("Protocol header overlaps the editor body.");
            RenderSearch(dark, width == 600, type);
            var about = new AboutPageView();
            about.InitializeComponent();
            about.DataContext = new AboutFixture();
            // Render the real content without displaying a native window or invoking updater code.
            var content = (FrameworkElement)about.Content;
            about.Content = null;
            content.DataContext = about.DataContext;
            Render(content, "About", 480, dark, type);
            foreach (var dialogName in new[] { "Utils.MessageBoxPageView", "Utils.InputBoxView",
                "Editor.PasswordPopupDialogView", "Editor.IconPopupDialogView", "Editor.DataSourceSelectorView",
                "Editor.Forms.AlternativeCredential.AlternativeCredentialEditView", "Editor.Forms.Argument.ArgumentEditView",
                "Settings.DataSource.SqliteSettingView", "Settings.DataSource.MysqlSettingView", "Settings.DataSource.PgsqlSettingView",
                "Host.ConnectionInfoView" })
            {
                var dialogType = typeof(FluentPage).Assembly.GetType("_1RM.View." + dialogName)!;
                var dialog = (FrameworkElement)Activator.CreateInstance(dialogType)!;
                dialogType.GetMethod("InitializeComponent")?.Invoke(dialog, null);
                FrameworkElement surface = dialog;
                if (dialog is Window window)
                {
                    surface = (FrameworkElement)window.Content;
                    window.Content = null;
                    surface.Resources.MergedDictionaries.Add(window.Resources);
                }
                surface.DataContext = new DialogFixture();
                if (dialogName == "Host.ConnectionInfoView") surface.DataContext = new {
                    WindowTitle = "连接信息 — 本地渲染样例", Summary = "模拟快照，不读取活动会话",
                    Sections = new[] { new _1RM.View.Host.ConnectionInfoSection("网络详细信息", new[] {
                        new _1RM.View.Host.ConnectionInfoRow("传输协议", "不可用"),
                        new _1RM.View.Host.ConnectionInfoRow("往返时间", "16 ms（模拟）"),
                        new _1RM.View.Host.ConnectionInfoRow("远程计算机", "demo-server.example.invalid") }) }
                };
                Render(surface, "Dialog-" + dialogName.Split('.').Last(), width == 1000 ? 560 : 360, dark, type, width == 600 ? 18 : 13);
            }
            var quick = new _1RM.View.Launcher.QuickConnectionView();
            var quickData = new QuickFixture(); quickData.SelectedProtocol = quickData.Protocols[0];
            quick.DataContext = quickData;
            Render(quick, "Launcher-Empty", width == 1000 ? 400 : 280, dark, type);
            for (var i = 0; i < 12; i++) quickData.ConnectHistory.Add(new _1RM.View.Launcher.QuickConnectionItem { Protocol = "RDP", Host = $"demo-server-{i}.example.invalid:3389" });
            Render(quick, "Launcher-Results", width == 1000 ? 400 : 280, dark, type, width == 600 ? 18 : 13);
            foreach (var name in new[] {
                "Settings.Theme.ThemeSettingView", "Settings.Launcher.LauncherSettingView",
                "Settings.DataSource.DataSourceView", "Settings.CredentialVault.CredentialVaultView",
                "Settings.ProtocolConfig.ProtocolRunnerSettingsPageView",
                "Settings.ProtocolConfig.ExternalRunnerSettings", "Settings.ProtocolConfig.ExternalSshRunnerSettings",
                "Editor.Forms.RdpFormView", "Editor.Forms.SshFormView", "Editor.Forms.VncFormView",
                "Editor.Forms.FtpFormView", "Editor.Forms.SftpFormView", "Editor.Forms.TelnetFormView",
                "Editor.Forms.SerialFormView", "Editor.Forms.RdpAppFormView", "Editor.Forms.LocalAppFormView",
                "Editor.Forms.Utils.HostView", "Editor.Forms.Utils.CredentialView" })
            {
                var viewType = typeof(FluentPage).Assembly.GetType("_1RM.View." + name)!;
                var subpage = (FrameworkElement)Activator.CreateInstance(viewType)!;
                viewType.GetMethod("InitializeComponent")?.Invoke(subpage, null);
                if (name.Contains("ThemeSetting")) subpage.DataContext = new { Appearance = new AppearanceFixture { FluentTheme = dark ? "Dark" : "Light" } };
                Render(subpage, name.Split('.').Last(), width, dark, type);
            }
        }
        ((IDisposable)appearance).Dispose();
    }
    static void RenderSearch(bool dark, bool compact, Type service)
    {
        var workspace = new FluentWorkspace();
        var search = (TextBox)workspace.FindName("Search");
        ((Panel)search.Parent).Children.Remove(search);
        search.ClearValue(TextBox.TextProperty);
        search.Margin = new Thickness(12);
        search.VerticalAlignment = VerticalAlignment.Center;
        FluentWorkspace.SetIsCompact(search, compact);
        Render(search, "Search-Empty", compact ? 280 : 640, dark, service, compact ? 20 : 13);
        search.Text = "研发测试 #RDP";
        Render(search, "Search-Typed", compact ? 280 : 640, dark, service, compact ? 20 : 13);
        search.IsEnabled = false;
        Render(search, "Search-Disabled", compact ? 280 : 640, dark, service, compact ? 20 : 13);
    }
    static void RenderNavigationAlignment(bool dark, bool compact, Type service)
    {
        var workspace = new FluentWorkspace();
        var samples = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        var labels = new[] { "SettingsLabel", "AboutLabel", "AppearanceLabel" }.Select(n => (TextBlock)workspace.FindName(n)).ToArray();
        foreach (var label in labels)
        {
            var button = (Button)((FrameworkElement)label.Parent).Parent;
            ((Panel)button.Parent).Children.Remove(button);
            button.DataContext = new { AboutViewModel = new { NewVersion = "1.0.99（模拟）" } };
            label.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            samples.Children.Add(button);
        }
        Render(samples, compact ? "NavigationCompact" : "NavigationAligned", compact ? 56 : 176, dark, service, compact ? 13 : 18);
        if (!compact)
        {
            var left = labels[0].TranslatePoint(new Point(), samples).X;
            if (labels.Any(label => Math.Abs(label.TranslatePoint(new Point(), samples).X - left) > 0.1))
                throw new InvalidOperationException("Sidebar labels are not aligned.");
        }
    }
    static void RenderSidebarTags(bool dark, int width, Type service)
    {
        var workspace = new FluentWorkspace();
        var tags = (ListBox)workspace.FindName("Tags");
        ((Panel)tags.Parent).Children.Remove(tags);
        tags.Visibility = Visibility.Visible;
        tags.Resources.MergedDictionaries.Add(workspace.Resources);
        var source = new ObservableCollection<_1RM.Model.Tag> {
            new("ordinary", false, 0), new("pinned", true, 1), new("很长的固定标签名称·模拟数据", true, 2)
        };
        for (var i = 0; i < 400; i++) source.Add(new _1RM.Model.Tag("tag-" + i.ToString("D3"), false, i + 3));
        var type = typeof(FluentWorkspace).Assembly.GetType("_1RM.View.FluentTagView")!;
        using var sorted = (IDisposable)Activator.CreateInstance(type, BindingFlags.NonPublic | BindingFlags.Instance,
            null, new object[] { source }, null)!;
        tags.ItemsSource = (System.Collections.IEnumerable)type.GetProperty("View", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(sorted)!;
        // Keep a stale ListBox selection while the actual filter activates another row.
        tags.SelectedItem = source[0];
        tags.DataContext = new { ActiveServerViewModel = new { SelectedTabName = source[1].Name } };
        Render(tags, "SidebarTags", width, dark, service, width == 140 ? 18 : 13);
        if (tags.ItemContainerGenerator.ContainerFromIndex(300) != null)
            throw new InvalidOperationException("Off-screen sidebar tags must remain virtualized.");
        tags.ItemsSource = null;
    }
    static void RenderAboutNavigation(bool dark, bool compact, Type service)
    {
        var samples = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        foreach (var version in new[] { "", "1.0.99（模拟）" })
        {
            var workspace = new FluentWorkspace();
            var button = (Button)workspace.FindName("AboutNavigation");
            ((Panel)button.Parent).Children.Remove(button);
            button.DataContext = new { AboutViewModel = new { NewVersion = version } };
            ((TextBlock)workspace.FindName("AboutLabel")).Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            button.Margin = new Thickness(8); samples.Children.Add(button);
            button.Measure(new Size(200, 60));
            button.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var badge = (Border)workspace.FindName("AboutUpdateBadge");
            if (badge.Visibility != (version.Length == 0 ? Visibility.Collapsed : Visibility.Visible))
                throw new InvalidOperationException($"About update indicator for '{version}' was {badge.Visibility}.");
        }
        Render(samples, compact ? "MenuAboutCompact" : "MenuAboutExpanded", compact ? 200 : 320, dark, service);
    }
    static void RenderSessionHeader(int width, bool dark, Type service)
    {
        using var fixture = new RemoteX.UiTesting.SessionHeaderFixture(width < 800 ? 12 : 3, longTitle: true);
        Render(fixture.View, "SessionHeaders", width, dark, service, width == 600 ? 20 : 13, () => {
            fixture.Layout(width, 60);
            fixture.CheckActionBounds();
        });
    }
    static void RenderArguments(int width, bool dark, Type service)
    {
        var app = new LocalApp { DisplayName = "演示应用", ExePath = @"C:\Apps\demo.exe", Address = "demo.example" };
        var form = new _1RM.View.Editor.Forms.LocalAppFormView();
        var alternate = new _1RM.View.Editor.Forms.AlternativeCredential.AlternativeCredentialListView();
        alternate.InitializeComponent();
        var slot = ((StackPanel)form.Content).Children.OfType<StackPanel>()
            .SelectMany(panel => panel.Children.OfType<ContentControl>())
            .Single(c => BindingOperations.GetBinding(c, Stylet.Xaml.View.ModelProperty)?.Path.Path == "AlternativeCredentialListViewModel");
        BindingOperations.ClearBinding(slot, Stylet.Xaml.View.ModelProperty);
        alternate.DataContext = new { New = app };
        slot.Content = alternate;
        var args = ((StackPanel)form.Content).Children.OfType<ArgumentListControl>().Single();
        var model = new _1RM.View.Editor.Forms.LocalAppFormViewModel(app);
        form.DataContext = model;
        var editor = new _1RM.View.Editor.ServerEditorPageView();
        editor.InitializeComponent();
        editor.DataContext = new { IsEditMode = true, CmdEditArgument = new NoOpCommand(), CmdToggleEditMode = new NoOpCommand() };
        editor.Content = new Border { Background = Brushes.Transparent, Padding = new Thickness(16), Child = form };
        ((Border)editor.Content).SetResourceReference(Border.BackgroundProperty, "FluentSurface");
        var size = width < 720 ? 16 : 13;
        Render(editor, "Editor-AppEmpty", width, dark, service, size, () => {
            if (((TextBlock)args.FindName("EmptyMessage")).Visibility != Visibility.Visible)
                throw new InvalidOperationException("Missing empty state.");
        }, width < 720 ? 830 : 560);
        app.ArgumentList.Add(new AppArgument { Name="服务器", Key="--host", AddBlankAfterKey=true, Value="demo.example" });
        app.ArgumentList.Add(new AppArgument { Name="端口", Key="-p", AddBlankAfterKey=true, Type=AppArgumentType.Int, Value="2222" });
        app.ArgumentList.Add(new AppArgument { Name="模式", Key="--mode=", Type=AppArgumentType.Selection,
            Selections = new() { ["auto"]="自动", ["manual"]="手动" }, Value="auto" });
        app.ArgumentList.Add(new AppArgument { Name="密钥", Key="--token=", Type=AppArgumentType.Secret, Value="fake-secret" });
        Render(editor, "Editor-AppArguments", width, dark, service, size, () => {
            var preview = (TextBox)args.FindName("CommandPreview");
            if (preview.Text.Contains("fake-secret") || !preview.Text.Contains("******") || !preview.Text.Contains("2222"))
                throw new InvalidOperationException("Incorrect or unmasked command preview.");
            if (preview.TranslatePoint(new Point(0, preview.ActualHeight), editor).Y > editor.ActualHeight)
                throw new InvalidOperationException("Clipped preview.");
        }, width < 720 ? 1320 : 820);
        editor.DataContext = new { IsEditMode = false, CmdEditArgument = new NoOpCommand(), CmdToggleEditMode = new NoOpCommand() };
        app.ArgumentList.Clear();
        app.ArgumentList.Add(new AppArgument { Name="配置文件", Key="--config=", Type=AppArgumentType.File, Value="demo.ini" });
        app.ArgumentList.Add(new AppArgument { Name="调试", Key="--debug", Type=AppArgumentType.Flag, Value="1", Description="详细日志" });
        app.ArgumentList.Add(new AppArgument { Name="缩放比例", Key="--scale=", Type=AppArgumentType.Float, Value="1.2" });
        app.ArgumentList.Add(new AppArgument { Name="主题", Key="--theme=", Type=AppArgumentType.Const, Value="system" });
        Render(editor, "Editor-AppValues", width, dark, service, size, () => {
            var preview = (TextBox)args.FindName("CommandPreview");
            if (!preview.Text.Contains("--debug") || !preview.Text.Contains("demo.ini"))
                throw new InvalidOperationException("Preview did not follow the parameter list.");
        }, width < 720 ? 1180 : 820);
        var dialog = new ArgumentEditView();
        dialog.InitializeComponent();
        var body = (FrameworkElement)dialog.Content;
        dialog.Content = null;
        body.Resources.MergedDictionaries.Add(dialog.Resources);
        body.DataContext = new ArgumentEditViewModel(app, new(), new AppArgument {
            Name="模式", Key="--mode=", Type=AppArgumentType.Selection, Selections = new() { ["auto"]="自动", ["manual"]="手动" }
        });
        Render(body, "Dialog-ArgumentEdit", Math.Min(width,480), dark, service, size, heightOverride: 710, bodyMaxHeight: 620);
        dialog.Close();
    }

    static void RenderEditor(int width, bool dark, Type service)
    {
        var editor = new _1RM.View.Editor.ServerEditorPageView();
        editor.InitializeComponent();
        var rdp = new _1RM.View.Editor.Forms.RdpFormView();
        var host = new _1RM.View.Editor.Forms.Utils.HostView();
        host.InitializeComponent();
        // Compose the real editor and its nested views without starting Stylet or opening a data source.
        var protocol = (ContentControl)editor.FindName("ProtocolForm");
        var endpoint = LogicalTreeHelper.GetChildren(((StackPanel)rdp.Content).Children[0]).OfType<ContentControl>()
            .Single(c => BindingOperations.GetBinding(c, Stylet.Xaml.View.ModelProperty)?.Path.Path == "HostViewModel");
        BindingOperations.ClearBinding(protocol, Stylet.Xaml.View.ModelProperty);
        BindingOperations.ClearBinding(endpoint, Stylet.Xaml.View.ModelProperty);
        var server = new _1RM.Model.Protocol.RDP { DisplayName = "演示服务器", Address = "" };
        editor.DataContext = new EditorFixture { Server = server };
        rdp.DataContext = new { New = server };
        host.DataContext = new _1RM.View.Editor.Forms.Utils.HostViewModel(server);
        endpoint.Content = host;
        protocol.Content = rdp;
        var save = (Button)editor.FindName("ButtonSave");
        save.Content = IoC.Translate("Add");
        save.IsEnabled = false;
        var body = (ScrollViewer)editor.FindName("ScrollViewerMain");
        var before = (TextBox)editor.FindName("BeforeScriptInput");
        var after = (TextBox)editor.FindName("AfterScriptInput");
        var address = (TextBox)host.FindName("AddressInput");
        var port = (TextBox)host.FindName("PortInput");
        var errors = (ItemsControl)host.FindName("AddressErrors");
        Rect Bounds(FrameworkElement element) => new(element.TranslatePoint(new Point(), editor), element.RenderSize);
        void ScrollTo(FrameworkElement field, double inset)
        {
            body.ScrollToVerticalOffset(body.VerticalOffset + Bounds(field).Top - Bounds(body).Top - inset);
            editor.UpdateLayout();
        }
        var fontSize = width == 320 ? 20 : 12;
        Render(editor, "Editor-Common", width, dark, service, fontSize, () => {
            if (Math.Abs(Bounds((FrameworkElement)editor.FindName("NameInput")).Left - Bounds(before).Left) > 1)
                throw new InvalidOperationException("Editor fields are misaligned.");
        }, heightOverride: 510);
        Render(editor, "Editor-Required", width, dark, service, fontSize, () => {
            ScrollTo(width >= 720 ? before : address, width >= 720 ? 8 : 104);
            if (!Validation.GetHasError(address) || errors.ActualHeight <= 0 || Bounds(errors).Top < Bounds(address).Bottom ||
                Math.Abs(Bounds(after).Left - Bounds(address).Left) > 1 || Math.Abs(Bounds(before).Left - Bounds(address).Left) > 1 ||
                Bounds(port).Right > Bounds(body).Right || Bounds(body).Bottom > Bounds(save).Top ||
                (width >= 720 ? Bounds(port).Left < Bounds(address).Right + 16 || Math.Abs(Bounds(port).Top - Bounds(address).Top) > 1
                              : Bounds(port).Top < Bounds(errors).Bottom))
                throw new InvalidOperationException($"Invalid editor layout at {width}: {Bounds(before)} {Bounds(address)} {Bounds(errors)} {Bounds(port)}");
        }, heightOverride: 510);
        address.SetCurrentValue(TextBox.TextProperty, "demo.example.org");
        save.IsEnabled = true;
        Render(editor, "Editor-Valid", width, dark, service, fontSize, () => {
            ScrollTo(width >= 720 ? before : address, width >= 720 ? 8 : 104);
            if (server.Address != "demo.example.org" || errors.Visibility != Visibility.Collapsed)
                throw new InvalidOperationException("Address validation did not clear.");
        }, heightOverride: 510);

        FrameworkElement Field(string name) => (FrameworkElement)rdp.FindName(name);
        var gateway = Field("GatewayModeSelector");
        var frame = Field("ControlOptionsFrame");
        var examples = (System.Windows.Controls.Primitives.ToggleButton)Field("ShowExamples");
        void CheckColumn(params FrameworkElement[] fields)
        {
            foreach (var field in fields)
                if (field.ActualWidth <= 0 || Math.Abs(Bounds(field).Left - Bounds(address).Left) > 1 ||
                    Bounds(field).Right > Bounds(body).Right - 8)
                    throw new InvalidOperationException($"Misaligned RDP field at {width}: {field.Name} {Bounds(field)} vs {Bounds(address)}.");
        }
        void Bottom() { body.ScrollToEnd(); editor.UpdateLayout(); }
        Render(editor, "Editor-RdpOptions", width, dark, service, fontSize, () => {
            Bottom();
            CheckColumn(gateway, frame);
            if (Field("GatewayFields").Visibility != Visibility.Collapsed ||
                Field("CommandExamples").Visibility != Visibility.Collapsed ||
                Field("ControlOptionsErrors").Visibility != Visibility.Collapsed)
                throw new InvalidOperationException("Unexpected default RDP section visibility.");
        }, heightOverride: 510);
        examples.IsChecked = true;
        server.RdpControlAdditionalSettings = "EnableAutoReconnect:i:0\nPinConnectionBar:i:1";
        Render(editor, "Editor-RdpExamples", width, dark, service, fontSize, () => {
            Bottom();
            CheckColumn(frame, Field("CommandExamples"));
            if (Bounds(Field("CommandExamples")).Top < Bounds(examples).Bottom ||
                Bounds(Field("CommandExamples")).Bottom > Bounds(body).Bottom + 1)
                throw new InvalidOperationException($"RDP examples not fully visible at {width}: {Bounds(Field("CommandExamples"))} in {Bounds(body)}.");
        }, heightOverride: 510);
        examples.IsChecked = false;
        server.GatewayMode = _1RM.Model.Protocol.EGatewayMode.UseTheseGatewayServerSettings;
        server.GatewayHostName = "gateway.example.org";
        server.RdpControlAdditionalSettings = "EnableAutoReconnect:i:invalid";
        save.IsEnabled = false;
        Render(editor, "Editor-RdpGateway", width, dark, service, fontSize, () => {
            ScrollTo(Field("GatewayHeading"), 8);
            CheckColumn(gateway, Field("GatewayHost"), Field("GatewayLogin"));
            if (Field("GatewayCredentials").Visibility != Visibility.Visible ||
                Bounds(Field("GatewayFields")).Bottom > Bounds(Field("ControlOptions")).Top + 1 ||
                server[nameof(server.RdpControlAdditionalSettings)] != IoC.Translate("RdpExpectedInteger", "EnableAutoReconnect") ||
                ((Border)frame).BorderBrush != editor.FindResource("FluentError") ||
                Field("ControlOptionsErrors").ActualHeight <= 0 || Bounds(Field("ControlOptionsErrors")).Top < Bounds(frame).Bottom)
                throw new InvalidOperationException("Missing gateway credentials or invalid error layout.");
        }, heightOverride: 620);
        server.GatewayLogonMethod = _1RM.Model.Protocol.EGatewayLogonMethod.SmartCard;
        editor.UpdateLayout();
        if (Field("GatewayCredentials").Visibility != Visibility.Collapsed)
            throw new InvalidOperationException("Smart card mode still shows password fields.");
        server.MstscModeEnabled = true;
        server.RdpFileAdditionalSettings = "selectedmonitors:s:0,2";
        Render(editor, "Editor-RdpFile", width, dark, service, fontSize, () => {
            var fileOptions = (FrameworkElement)Field("TextBoxRdpFileAdditionalSettings").Parent;
            ScrollTo(fileOptions, 180);
            CheckColumn(fileOptions);
            if (Field("ControlOptions").Visibility != Visibility.Collapsed || Field("GatewayFields").Visibility != Visibility.Collapsed)
                throw new InvalidOperationException("RDP control settings are still visible in mstsc mode.");
        }, heightOverride: 510);
    }

    static void Render(FrameworkElement view, string name, int width, bool dark, Type service, double fontSize = 13,
        Action? beforeCapture = null, int? heightOverride = null, int? bodyMaxHeight = null)
    {
        var height = name.StartsWith("Search-") ? 80 : name.StartsWith("Navigation") ? 140 : name.StartsWith("Session") || name.StartsWith("MenuAbout") ? 60 : name == "About" ? 460 : name.StartsWith("Dialog-") ? 500 : name == "Launcher-Empty" ? (int)Math.Ceiling(Math.Max(46, fontSize * 1.6 + 20)) : name == "Launcher-Results" ? (int)Math.Ceiling(Math.Max(46, fontSize * 1.6 + 20) + 8 * Math.Max(40, fontSize * 2.4 + 10)) : 680;
        height = heightOverride ?? height;
        view.Resources["FluentDialogBodyMaxHeight"] = (double)(bodyMaxHeight ?? (height - 144));
        view.Resources["FluentDialogFieldMaxWidth"] = (double)width - 64;
        FluentLauncher.SetSearchHeight(view, Math.Max(46, fontSize * 1.6 + 20));
        FluentLauncher.SetRowHeight(view, Math.Max(40, fontSize * 2.4 + 10));
        service.GetMethod("ApplyPalette", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { view.Resources, dark, false });
        service.GetMethod("ApplyAliases", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { view.Resources });
        FluentPage.SetNarrow(view, width < 720);
        view.Resources["GlobalFontSize"] = fontSize;
        view.Resources["GlobalFontSizeBody"] = fontSize;
        view.Resources["TextFontSize"] = fontSize;
        view.Resources["GlobalFontSizeTitle"] = fontSize + 5;
        view.Resources["GlobalFontSizeSubtitle"] = fontSize + 2;
        view.Resources["GlobalFontSizeSmall"] = fontSize - 1;
        view.Width = double.NaN; view.Height = double.NaN;
        var stage = new Grid { Width = width, Height = height, Background = (Brush)view.Resources["FluentCanvas"] };
        var adorner = name.StartsWith("Editor-") ? new AdornerDecorator { Child = view } : null;
        stage.Children.Add(adorner ?? view);
        if (adorner != null)
        {
            // Detached WPF views cache their old measure pass between off-screen scenarios.
            foreach (var child in RemoteX.UiTesting.LauncherFixture.Descendants<FrameworkElement>(view))
                child.InvalidateMeasure();
            view.InvalidateMeasure();
        }
        view.SetValue(TextElement.FontFamilyProperty, new FontFamily("Microsoft YaHei"));
        view.SetValue(TextElement.FontSizeProperty, fontSize);
        view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        stage.Measure(new Size(width,height)); stage.Arrange(new Rect(0,0,width,height)); stage.UpdateLayout();
        LoadChildren(view);
        stage.Measure(new Size(width,height)); stage.Arrange(new Rect(0,0,width,height)); stage.UpdateLayout();
        beforeCapture?.Invoke();
        if (adorner != null) stage.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        stage.UpdateLayout();
        foreach(var scale in new[] {1.0,1.5,2.0})
        {
            var bitmap = new RenderTargetBitmap((int)(width*scale),(int)(height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            bitmap.Render(stage);
            var directory = AppDir + @"\screenshots"; Directory.CreateDirectory(directory);
            using var file = File.Create(Path.Combine(directory,$"{name}-{(dark?"Dark":"Light")}-{width}-{scale*100:0}.png"));
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); encoder.Save(file);
        }
        view.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        if (adorner != null) adorner.Child = null;
        else stage.Children.Remove(view);
        Console.WriteLine($"Rendered {name} {width} dark={dark}");
    }
    static void LoadChildren(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is FrameworkElement element) element.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            LoadChildren(child);
        }
    }
}
