using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using _1RM;
using _1RM.Model.Protocol;
using _1RM.Service;
using _1RM.Service.RustSsh;
using _1RM.Service.RustVnc;
using _1RM.View.Editor.Forms;
using _1RM.View;
using _1RM.View.ErrorReport;
using _1RM.View.Host.ProtocolHosts;
using _1RM.View.Settings;
using _1RM.View.Utils;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RemoteX.UiTesting;
using Shawn.Utils.Interface;
using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace Tests.ViewModel;

[TestClass, DoNotParallelize]
public class TerminalFailureUiTests
{
    private sealed class ResourceLanguageService : ILanguageService
    {
        public void AddXamlLanguageResources(string code, string fullName) { }
        public string Translate(string key) => Application.Current.TryFindResource(key) as string ?? key;
        public string Translate(Enum key) => Translate(key.ToString());
        public string Translate(string key, params object[] values) => string.Format(Translate(key), values);
    }

    private static void Sta(Action action) => WpfTestHost.Run(() =>
    {
        var previous = IoC.GetByType;
        var resources = new ResourceDictionary();
        var configuration = new ConfigurationService(new KeywordMatchService(), new _1RM.Service.Configuration());
        var settings = new SettingsPageViewModel(null!, null!);
        IoC.GetByType = (type, _) => type == typeof(SettingsPageViewModel) ? settings
            : type == typeof(ConfigurationService) ? configuration
            : type == typeof(ILanguageService) ? new ResourceLanguageService() : null;
        try
        {
            foreach (var path in new[] {
                "Shawn.Utils.WpfResources;component/Converter/Converter.xaml",
                "Shawn.Utils.WpfResources;component/Theme/Basic/Default.xaml",
                "Shawn.Utils.WpfResources;component/Theme/DefaultTheme.xaml",
                "RemoteX;component/Resources/Converter/Converter.xaml",
                "RemoteX;component/Resources/Icons/SVG.xaml",
                "RemoteX;component/Resources/Languages/zh-cn.xaml" })
                resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/" + path) });
            Application.Current.Resources.MergedDictionaries.Add(resources);
            action();
        }
        finally
        {
            Application.Current.Resources.MergedDictionaries.Remove(resources);
            IoC.GetByType = previous;
        }
    });

    [TestMethod]
    public void VncWarningOnlyAppliesToInternalRunner() => Sta(() =>
    {
        var app = XDocument.Load(Path.Combine(SessionHeaderFixture.FindRoot(), "Ui/App.xaml"));
        var inline = app.Descendants().First(e => e.Name.LocalName == "ResourceDictionary" && !e.HasAttributes);
        foreach (var ns in app.Root!.Attributes().Where(a => a.IsNamespaceDeclaration))
            inline.SetAttributeValue(ns.Name, ns.Value);
        var styles = (ResourceDictionary)XamlReader.Parse(inline.ToString());
        Application.Current.Resources.MergedDictionaries.Add(styles);
        try
        {
            var view = new VncFormView();
            var notice = Find<Border>(view, "VncSecurityNotice");
            void SelectRunner(bool builtIn)
            {
                view.DataContext = new { New = new { SelectedRunnerIsInternalRunner = builtIn } };
                view.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.DataBind);
                Assert.AreEqual(builtIn ? Visibility.Visible : Visibility.Collapsed, notice.Visibility);
            }
            SelectRunner(true);
            var message = Find<TextBlock>(view, "VncSecurityMessage");
            StringAssert.Contains(message.Text, "不加密");
            StringAssert.Contains(message.Text, "VPN");
            StringAssert.Contains(message.Text, "SSH");
            SelectRunner(false);
            SelectRunner(true);
        }
        finally { Application.Current.Resources.MergedDictionaries.Remove(styles); }
    });

    [TestMethod]
    public void VncAdviceNamesThePasswordOptionInEveryLanguage() => Sta(() =>
    {
        foreach (var file in LanguagesResources.Files)
        {
            var dictionary = new ResourceDictionary { Source = new Uri("pack://application:,,,/RemoteX;component/Resources/Languages/" + file) };
            var option = (string)dictionary["Ask for password when open connect"];
            var instructions = string.Format((string)dictionary["VncPasswordRequired"], option);
            Assert.IsFalse(string.IsNullOrWhiteSpace(option), file);
            StringAssert.Contains(instructions, option, file);
            var warning = (string)dictionary["VncSecurityWarning"];
            StringAssert.Contains(warning, "VPN", file);
            StringAssert.Contains(warning, "SSH", file);
        }
    });

    [TestMethod]
    public void VncMissingPasswordShowsLocalizedInstructionsInSession() => Sta(() =>
    {
        var host = VncHost.Create(new VNC());
        try
        {
            typeof(VncHost).GetMethod("OnDisconnected", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(host, new object[] { VncRustNative.PasswordRequired });
            Assert.AreEqual(ProtocolHostStatus.Disconnected, host.Status);
            Assert.AreEqual(Visibility.Visible, Find<Grid>(host, "GridMessageBox").Visibility);
            var message = Find<TextBlock>(host, "TbMessage").Text;
            StringAssert.Contains(message, "需要密码");
            StringAssert.Contains(message, IoC.Translate("Ask for password when open connect"));
        }
        finally { host.Close(); }
    });

    [TestMethod]
    public void DialogUsesMaskedResponseAndIdentifiesDestination() => Sta(() =>
    {
        var model = new SshChallengeViewModel("SFTP · demo@example.invalid:22", "Verification code:");
        var dialog = new SshChallengeView(model);
        try
        {
            Assert.AreSame(model, dialog.DataContext);
            Assert.IsInstanceOfType<PasswordBox>(dialog.FindName("Answer"));
            Assert.AreEqual("输入凭据", dialog.Title);
        }
        finally { dialog.Close(); }
    });

    private static FieldInfo Field(Type type, string name) => type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static T Find<T>(FrameworkElement view, string name) where T : FrameworkElement => (T)view.FindName(name);
    private static void BeginSimulatedAttempt(RustTerminalHost host, int attempt)
    {
        Field(typeof(RustTerminalHost), "_connectRequested").SetValue(host, true);
        Field(typeof(RustTerminalHost), "_connectionAttempt").SetValue(host, attempt);
    }
    private static void AssertDisposed(SshRustBridge bridge) => Assert.IsTrue((bool)Field(typeof(SshRustBridge), "_disposed").GetValue(bridge)!);

    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void FailedTerminalCreationStaysInTabReleasesConnectionAndAllowsRetry(bool missingDll) => Sta(() =>
    {
        var attempts = 0;
        var host = new RustTerminalHost(new SSH(), () =>
        {
            attempts++;
            throw missingDll ? new XamlParseException("constructor", new DllNotFoundException()) : new InvalidOperationException();
        });
        var closed = 0;
        host.OnClosed = _ => closed++;
        try
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                BeginSimulatedAttempt(host, attempt);
                using var bridge = new SshRustBridge(); // No Connect call or real credentials.
                host.CompleteConnectionAttempt(attempt, bridge, Encoding.UTF8, null);
                AssertDisposed(bridge);
                Assert.AreEqual(ProtocolHostStatus.Disconnected, host.Status);
                Assert.IsFalse(host.HasConnected);
                Assert.IsFalse((bool)Field(typeof(RustTerminalHost), "_connectRequested").GetValue(host)!);
                Assert.IsNull(Field(typeof(RustTerminalHost), "_bridge").GetValue(host));
                Assert.IsNull(Field(typeof(RustTerminalHost), "_connection").GetValue(host));
                Assert.AreEqual(0, Find<Grid>(host, "TerminalHost").Children.Count);
                Assert.AreEqual(Visibility.Collapsed, Find<Control>(host, "GridLoading").Visibility);
                Assert.AreEqual(Visibility.Visible, Find<Grid>(host, "GridMessageBox").Visibility);
                Assert.AreEqual(Visibility.Visible, Find<Button>(host, "BtnReconn").Visibility);
                Assert.AreEqual(IoC.Translate(missingDll ? TerminalInitialization.MissingDependency : TerminalInitialization.Failed),
                    Find<TextBlock>(host, "TbMessage").Text);
                Assert.AreEqual(0, closed, "An initialization failure must not automatically close the tab.");
            }
            Assert.AreEqual(2, attempts);
            Find<Button>(host, "BtnCancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(1, closed);
        }
        finally { host.Close(); }
    });

    [TestMethod]
    public void LateConnectionCompletionAfterCloseOrReconnectIsDiscarded() => Sta(() =>
    {
        var host = new RustTerminalHost(new SSH(), () => throw new AssertFailedException("Stale result created a terminal"));
        try
        {
            BeginSimulatedAttempt(host, 1);
            host.Close();
            using var first = new SshRustBridge();
            host.CompleteConnectionAttempt(1, first, Encoding.UTF8, null);
            AssertDisposed(first);
            BeginSimulatedAttempt(host, 3);
            using var second = new SshRustBridge();
            host.CompleteConnectionAttempt(1, second, Encoding.UTF8, null);
            AssertDisposed(second);
            Assert.AreEqual(Visibility.Collapsed, Find<Grid>(host, "GridMessageBox").Visibility);
        }
        finally { host.Close(); }
    });

    [TestMethod]
    public void ConnectLoaderFailureUsesRestartAdviceButAuthenticationErrorKeepsItsMessage() => Sta(() =>
    {
        var host = new RustTerminalHost(new SSH(), () => throw new AssertFailedException("Failed connect created a terminal"));
        try
        {
            BeginSimulatedAttempt(host, 1);
            using var missing = new SshRustBridge();
            host.CompleteConnectionAttempt(1, missing, Encoding.UTF8, null, "missing native library", new DllNotFoundException());
            AssertDisposed(missing);
            Assert.AreEqual(IoC.Translate(TerminalInitialization.MissingDependency), Find<TextBlock>(host, "TbMessage").Text);
            BeginSimulatedAttempt(host, 2);
            using var denied = new SshRustBridge();
            host.CompleteConnectionAttempt(2, denied, Encoding.UTF8, null, "Authentication failed");
            AssertDisposed(denied);
            Assert.AreEqual("Authentication failed", Find<TextBlock>(host, "TbMessage").Text);
        }
        finally { host.Close(); }
    });

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ConnectionFailureActionsRemainReadableOnBlack(bool dark) => Sta(() =>
    {
        var host = new RustTerminalHost(new SSH());
        try
        {
            FluentAppearanceService.ApplyPalette(host.Resources, dark, false);
            FluentAppearanceService.ApplyAliases(host.Resources);
            host.Resources["GlobalFontSizeBody"] = 14d;
            host.Resources["GlobalFontFamily"] = new FontFamily("Microsoft YaHei UI");
            BeginSimulatedAttempt(host, 1);
            using var bridge = new SshRustBridge();
            host.CompleteConnectionAttempt(1, bridge, Encoding.UTF8, null,
                "SSH connection failed: 由于目标计算机积极拒绝，无法连接。(os error 10061)");

            host.Measure(new Size(720, 240));
            host.Arrange(new Rect(0, 0, 720, 240));
            host.UpdateLayout();
            var reconnect = Find<Button>(host, "BtnReconn");
            var dismiss = Find<Button>(host, "BtnCancel");
            static double Luminance(Color color) => 0.2126 * color.ScR + 0.7152 * color.ScG + 0.0722 * color.ScB;
            foreach (var action in new[] { reconnect, dismiss })
            {
                Assert.IsTrue(action.Focusable && action.IsEnabled);
                Assert.IsTrue(action.ActualWidth >= 96 && action.ActualHeight >= 34);
                var background = ((SolidColorBrush)action.Background).Color;
                var foreground = ((SolidColorBrush)action.Foreground).Color;
                Assert.AreEqual((byte)255, background.A);
                var a = Luminance(background);
                var b = Luminance(foreground);
                Assert.IsTrue((Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05) >= 4.5, action.Name);
                var ring = (Border)action.Template.FindName("FocusRing", action);
                var focus = (DependencyPropertyKey)typeof(UIElement).GetField("IsKeyboardFocusedPropertyKey",
                    BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
                action.SetValue(focus, true);
                Assert.AreEqual(Visibility.Visible, ring.Visibility);
                action.SetValue(focus, false);
                Assert.AreEqual(Visibility.Collapsed, ring.Visibility);
            }

            var dir = Path.Combine(SessionHeaderFixture.FindRoot(), "artifacts/terminal-failure-tests/previews");
            Directory.CreateDirectory(dir);
            var bitmap = new RenderTargetBitmap(720, 240, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(host);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(dir, dark ? "ssh-error-dark.png" : "ssh-error-light.png"))) encoder.Save(stream);

            FluentAppearanceService.ApplyPalette(host.Resources, dark, true);
            host.UpdateLayout();
            Assert.AreEqual(SystemColors.HighlightTextBrush, reconnect.Foreground);
            Assert.AreEqual(SystemColors.HighlightBrush, reconnect.Background);
            Assert.AreEqual(SystemColors.WindowTextBrush, dismiss.Foreground);
            Assert.AreEqual(SystemColors.WindowBrush, dismiss.Background);
        }
        finally { host.Close(); }
    });

    [TestMethod]
    public void RealTerminalCanInitializeAndCloseWithoutConnectingToAServer() => Sta(() =>
    {
        var host = new RustTerminalHost(new SSH());
        using var bridge = new SshRustBridge();
        try
        {
            BeginSimulatedAttempt(host, 1);
            host.CompleteConnectionAttempt(1, bridge, Encoding.UTF8, null);
            Assert.AreEqual(ProtocolHostStatus.Connected, host.Status);
            Assert.AreEqual(1, Find<Grid>(host, "TerminalHost").Children.Count);
            Assert.AreEqual(Visibility.Collapsed, Find<Grid>(host, "GridMessageBox").Visibility);
            host.Close();
            AssertDisposed(bridge);
            Assert.AreEqual(ProtocolHostStatus.Disconnected, host.Status);
        }
        finally { host.Close(); }
    });

    [TestMethod]
    public void HostCapturesTabOnlyWhileConnectedAndCanReuseTheTerminal() => Sta(() =>
    {
        var host = new RustTerminalHost(new SSH());
        using var source = new HwndSource(new HwndSourceParameters("Terminal routed input test"));
        using var first = new SshRustBridge();
        using var second = new SshRustBridge();
        try
        {
            Assert.IsTrue(host.TryAttachConnection(first, Encoding.UTF8, null));
            var terminal = Find<Grid>(host, "TerminalHost").Children[0] as UIElement;
            Assert.IsNotNull(terminal);
            bool TabHandled()
            {
                var key = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Tab)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent,
                };
                terminal.RaiseEvent(key);
                return key.Handled;
            }
            Assert.IsTrue(TabHandled(), "The host must install the terminal input handler.");
            host.Close();
            Assert.IsFalse(TabHandled(), "Disconnected tabs must allow focus navigation to error controls.");
            Assert.IsTrue(host.TryAttachConnection(second, Encoding.UTF8, null));
            Assert.AreSame(terminal, Find<Grid>(host, "TerminalHost").Children[0]);
            Assert.IsTrue(TabHandled());
        }
        finally { host.Close(); }
    });

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void FeedbackDialogOnlyOffersCurrentGithubAndCanClose(bool dark) => Sta(() =>
    {
        // This constructor only creates the UI: it does not read logs or send telemetry.
        var window = new ErrorReportWindow();
        try
        {
            FluentAppearanceService.ApplyPalette(window.Resources, dark, false);
            FluentAppearanceService.ApplyAliases(window.Resources);
            var button = Find<Button>(window, "GitHubFeedbackButton");
            Assert.AreEqual("https://github.com/aiclu/RemoteX/issues", button.ToolTip);
            Assert.AreEqual("github.com/aiclu/RemoteX", Find<TextBlock>(window, "GitHubFeedbackAddress").Text);
            Assert.IsNull(typeof(ErrorReportWindow).GetMethod("ButtonSendByEmail_OnClick", BindingFlags.Instance | BindingFlags.NonPublic));
            var root = (Grid)window.Content;
            root.Measure(new Size(696, 496)); root.Arrange(new Rect(0, 0, 696, 496)); root.UpdateLayout();
            Assert.IsTrue(button.ActualWidth >= 220);
            var address = Find<TextBlock>(window, "GitHubFeedbackAddress");
            Assert.IsTrue(address.ActualWidth >= address.DesiredSize.Width - 1);
            var previewDirectory = Path.Combine(SessionHeaderFixture.FindRoot(), "artifacts/terminal-failure-tests/previews");
            Directory.CreateDirectory(previewDirectory);
            var bitmap = new RenderTargetBitmap(696, 496, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(previewDirectory, dark ? "feedback-dark.png" : "feedback-light.png"))) encoder.Save(stream);
            var closed = false;
            window.Closed += (_, _) => closed = true;
            Find<Button>(window, "BtnClose").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(closed);
        }
        finally { window.Close(); }
    });

    [TestMethod]
    public void AllLanguagesIncludeDependencyAdviceAndNoObsoleteContactText() => Sta(() =>
    {
        foreach (var file in LanguagesResources.Files)
        {
            var dictionary = new ResourceDictionary { Source = new Uri("pack://application:,,,/RemoteX;component/Resources/Languages/" + file) };
            var csv = File.ReadAllLines(Path.Combine(SessionHeaderFixture.FindRoot(), "Ui/Resources/Languages/glossary", Path.ChangeExtension(file, ".csv")));
            foreach (var key in new[] { TerminalInitialization.MissingDependency, TerminalInitialization.InvalidDependency,
                TerminalInitialization.Failed, "error_report_how_help_us_improve" })
            {
                var value = dictionary[key] as string;
                Assert.IsFalse(string.IsNullOrWhiteSpace(value), file + ": " + key);
                Assert.AreEqual(key + ";" + value, csv.Single(line => line.StartsWith(key + ";", StringComparison.Ordinal)));
                Assert.IsFalse(value.Contains("QQ群", StringComparison.Ordinal) || value.Contains("168542318", StringComparison.Ordinal));
            }
            Assert.IsFalse(dictionary.Contains("error_report_send_by_email"));
        }
    });
}
