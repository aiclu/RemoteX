using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using _1RM.Service;
using _1RM.Service.Locality;
using _1RM.Utils;
using _1RM.View.Editor;
using _1RM.View.Launcher;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using IoC = _1RM.IoC;

namespace Tests.ViewModel;

[TestClass, DoNotParallelize]
public class QuickConnectionHistoryTests
{
    private const string Host = "demo.example.invalid:2222";
    private static readonly FieldInfo Settings = typeof(LocalityConnectRecorder)
        .GetField("_settings", BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly FieldInfo Loaded = typeof(LocalityConnectRecorder)
        .GetField("_isLoaded", BindingFlags.NonPublic | BindingFlags.Static)!;
    private readonly AppPathHelper _previousPaths = AppPathHelper.Instance;
    private readonly IoC.GetByTypeDelegate _previousIoC = IoC.GetByType;
    private readonly object? _previousSettings = Settings.GetValue(null);
    private readonly object? _previousLoaded = Loaded.GetValue(null);

    [TestInitialize]
    public void SetUp()
    {
        TestInit.Init();
        var get = IoC.GetByType;
        var locality = new LocalityService();
        IoC.GetByType = (type, key) => type == typeof(LocalityService) ? locality : get(type, key);
        UnSafeStringEncipher.Init("RemoteX.UnitTests.NonProduction");
        // Never use a cached history from a different profile.
        Settings.SetValue(null, new LocalityConnectRecorderSettings());
        Loaded.SetValue(null, false);
    }

    [TestCleanup]
    public void RestoreProfile()
    {
        Settings.SetValue(null, _previousSettings);
        Loaded.SetValue(null, _previousLoaded);
        IoC.GetByType = _previousIoC;
        AppPathHelper.Instance = _previousPaths;
    }

    private static PasswordPopupDialogViewModel Prompt(bool useKey = false) =>
        new(canUsePrivateKeyForConnect: true, canRememberInfo: true)
        {
            UserName = "test-user",
            Password = "test-password",
            PrivateKey = "test-key.pem",
            UsePrivateKeyForConnect = useKey
        };

    private static JObject[] ReadHistory() => JObject.Parse(File.ReadAllText(LocalityConnectRecorder.JsonPath))
        ["QuickConnectionHistory"]!.Children<JObject>().ToArray();

    private static void AssertAddressOnly(JObject entry, string protocol)
    {
        CollectionAssert.AreEquivalent(new[] { "Host", "Protocol" }, entry.Properties().Select(p => p.Name).ToArray());
        var item = entry.ToObject<QuickConnectionItem>()!;
        Assert.AreEqual(Host, item.Host);
        Assert.AreEqual(protocol, item.Protocol);
        Assert.AreEqual(("", "", ""), item.GetUserPassword());
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void UncheckedRemembersOnlyAddressAndProtocolWithoutChangingSessionInputs(bool useKey)
    {
        var prompt = Prompt(useKey);
        Assert.IsTrue(prompt.CanRememberInfo);
        Assert.IsFalse(prompt.IsRememberInfo);
        QuickConnectionViewModel.SaveHistory(Host, "SSH", prompt);

        AssertAddressOnly(ReadHistory().Single(), "SSH");
        Assert.AreEqual(("test-user", "test-password", "test-key.pem"), (prompt.UserName, prompt.Password, prompt.PrivateKey));
        Assert.AreEqual(useKey, prompt.UsePrivateKeyForConnect);
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CheckedEncryptsOnlyTheActiveLoginMethod(bool useKey)
    {
        var prompt = Prompt(useKey);
        prompt.IsRememberInfo = true;
        QuickConnectionViewModel.SaveHistory(Host, "SFTP", prompt);

        var entry = ReadHistory().Single();
        var json = entry.ToString();
        Assert.IsFalse(json.Contains(prompt.UserName) || json.Contains(prompt.Password) || json.Contains(prompt.PrivateKey));
        var item = entry.ToObject<QuickConnectionItem>()!;
        Assert.AreEqual(useKey ? ("test-user", "", "test-key.pem") : ("test-user", "test-password", ""),
            item.GetUserPassword());
    }

    [TestMethod]
    public void UncheckingReplacesOldCredentialsOnlyForTheSameAddressAndProtocol()
    {
        var prompt = Prompt();
        prompt.IsRememberInfo = true;
        QuickConnectionViewModel.SaveHistory(Host, "SSH", prompt);
        QuickConnectionViewModel.SaveHistory(Host, "SFTP", prompt);
        QuickConnectionViewModel.SaveHistory("other.invalid", "SSH", prompt);
        var before = ReadHistory();

        var next = Prompt();
        Assert.IsTrue(next.IsRememberInfo);
        next.IsRememberInfo = false;
        QuickConnectionViewModel.SaveHistory(Host, "SSH", next);

        var after = ReadHistory();
        Assert.AreEqual(3, after.Length);
        AssertAddressOnly(after[0], "SSH");
        Assert.IsTrue(JToken.DeepEquals(before[0], after[1]));
        Assert.IsTrue(JToken.DeepEquals(before[1], after[2]));
        var current = LocalityConnectRecorder.QuickConnectionHistoryGetAll().First();
        Assert.AreEqual(("", "", ""), current.GetUserPassword());
    }

    [TestMethod]
    public void UncheckingTheRealDialogChangesTheHistoryAndTheNextDialogDefault() => WpfTestHost.Run(() =>
    {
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
        Application.Current.Resources.MergedDictionaries.Add(resources);
        PasswordPopupDialogView? view = null;
        try
        {
            var prompt = Prompt();
            prompt.IsRememberInfo = true;
            view = new PasswordPopupDialogView { DataContext = prompt };
            view.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var remember = (CheckBox)view.FindName("CbRememberMe");
            Assert.AreEqual(true, remember.IsChecked);
            remember.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
            Assert.IsFalse(prompt.IsRememberInfo);
            Assert.IsFalse(Prompt().IsRememberInfo);
            QuickConnectionViewModel.SaveHistory(Host, "SSH", prompt);
            AssertAddressOnly(ReadHistory().Single(), "SSH");
        }
        finally
        {
            view?.Close();
            Application.Current.Resources.MergedDictionaries.Remove(resources);
        }
    });

    [TestMethod]
    public void ASecondPromptCannotOptInAnAlreadyOpenUncheckedPrompt()
    {
        var first = Prompt();
        Assert.IsFalse(first.IsRememberInfo);
        Prompt().IsRememberInfo = true;
        QuickConnectionViewModel.SaveHistory(Host, "SSH", first);
        AssertAddressOnly(ReadHistory().Single(), "SSH");
    }

    [TestMethod]
    public void DisabledHistoryDoesNotWriteEvenIfThePromptWasChecked()
    {
        var prompt = Prompt();
        prompt.IsRememberInfo = true;
        IoC.Get<ConfigurationService>().Launcher.AllowSaveInfoInQuickConnect = false;
        QuickConnectionViewModel.SaveHistory(Host, "SSH", prompt);
        Assert.IsFalse(File.Exists(LocalityConnectRecorder.JsonPath));
    }

    [TestMethod]
    public void HiddenOrAbsentCheckboxNeverPersistsCredentials()
    {
        var prompt = Prompt();
        prompt.IsRememberInfo = true;
        prompt.CanRememberInfo = false;
        QuickConnectionViewModel.SaveHistory(Host, "SSH", prompt);
        QuickConnectionViewModel.SaveHistory(Host, "Telnet", null);
        var history = ReadHistory();
        AssertAddressOnly(history[0], "Telnet");
        AssertAddressOnly(history[1], "SSH");
    }
}
