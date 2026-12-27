using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using _1RM.Model.ProtocolRunner;
using _1RM.Service;
using _1RM.Service.DataSource.Model;
using _1RM.Service.RustFtp;
using _1RM.Service.RustSsh;
using _1RM.View.Settings.DataSource;
using _1RM.View.Settings.ProtocolConfig;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;

namespace Tests.Service;

[TestClass, DoNotParallelize]
public sealed class HardeningTests
{
    private sealed class TempFolder : IDisposable
    {
        public DirectoryInfo Directory { get; } = new(TestInit.CreateDirectory());
        public void Dispose() => Directory.Delete(true);
    }

    private static readonly string Key = "SHA256:" + new string('a', 43);

    private static int Verify(SshHostTrust trust, string host, ushort port, string key)
    {
        var ptr = Marshal.StringToCoTaskMemUTF8(key);
        try { return trust.Bind(host, port)(ptr, (nuint)Encoding.UTF8.GetByteCount(key)); }
        finally { Marshal.FreeCoTaskMem(ptr); }
    }

    [TestMethod]
    public void VerifyOncePerEndpointAndRejectChangedOrUnreadableKeys()
    {
        using var temp = new TempFolder();
        var root = temp.Directory;
        int prompts = 0;
        SshHostTrust Client() => new(root.FullName, (_, _) =>
        {
            Interlocked.Increment(ref prompts);
            return true;
        });
        Parallel.For(0, 12, _ => Assert.AreEqual(1, Verify(Client(), "TEST.invalid", 22, Key)));
        Assert.AreEqual(1, prompts);
        var changed = Client();
        Assert.AreEqual(0, Verify(changed, "test.invalid", 22, "SHA256:" + new string('b', 43)));
        Assert.IsNotNull(changed.Error);
        Assert.AreEqual(1, Verify(Client(), "test.invalid", 22, Key));
        Assert.AreEqual(1, prompts);
        File.WriteAllText(root.GetFiles().Single().FullName, "invalid");
        Assert.AreEqual(0, Verify(Client(), "test.invalid", 22, Key));
        Assert.AreEqual(1, Verify(Client(), "test.invalid", 2222, Key));
        Assert.AreEqual(1, Verify(Client(), "other.invalid", 22, Key));
        Assert.AreEqual(3, prompts);
    }

    [TestMethod]
    public void CancelAndInvalidInputNeverPersistOrTrustAHost()
    {
        using var temp = new TempFolder();
        var root = temp.Directory;
        var client = new SshHostTrust(root.FullName, (_, _) => false);
        Assert.AreEqual(0, Verify(client, "example.invalid", 22, Key));
        Assert.AreEqual(0, Verify(client, "example.invalid", 22, "invalid"));
        Assert.AreEqual(0, client.Bind("example.invalid", 22)(IntPtr.Zero, nuint.MaxValue));
        var accept = new SshHostTrust(root.FullName, (_, _) => true);
        Assert.AreEqual(0, Verify(accept, "test\n.invalid", 22, Key));
        Assert.AreEqual(0, Verify(accept, "test.invalid", 22, Key[..^1] + "\n"));
        Assert.AreEqual(0, root.GetFiles().Length);
    }

    [DataTestMethod]
    [DataRow(0, 1)]
    [DataRow(1, 2)]
    [DataRow(300000, 3)]
    public void DirectoryReadsExactUtf8LengthEvenWhenItGrows(int extra, int expectedCalls)
    {
        var name = new string('x', 120);
        string json = JsonConvert.SerializeObject(Enumerable.Range(0, 1600).Select(i => new { name = $"资料-{i}-{name}" }));
        var data = Encoding.UTF8.GetBytes(json.PadRight(json.Length + 256 * 1024 + extra - Encoding.UTF8.GetByteCount(json)));
        int calls = 0;
        int Read(long handle, string path, byte[] buffer, nuint capacity, out nuint written, byte[] error, nuint errorSize)
        {
            calls++;
            Assert.AreEqual((nuint)buffer.Length, capacity);
            written = extra == 300000 && calls == 1 ? capacity + 1 : (nuint)data.Length;
            if (written <= capacity) data.CopyTo(buffer, 0);
            return 0;
        }
        var items = RustFtpBridge.ReadDirectory(Read, 7, "/test");
        Assert.AreEqual(expectedCalls, calls);
        Assert.AreEqual(1600, items.Count);
        Assert.AreEqual($"资料-1599-{name}", items[^1].Name);
    }

    [TestMethod]
    public void UnboundedDirectoryAndNativeErrorsFailBeforeDecoding()
    {
        foreach (var size in new nuint[] { nuint.MaxValue, 64 * 1024 * 1024 + 1, 0, 1 })
        {
            int calls = 0;
            int Read(long h, string p, byte[] b, nuint capacity, out nuint length, byte[] err, nuint errorSize)
            {
                calls++;
                length = size == 0 ? capacity + 1 : size;
                return size == 1 ? -4 : 0;
            }
            Assert.ThrowsException<InvalidOperationException>(() => RustFtpBridge.ReadDirectory(Read, 1, "/"));
            Assert.AreEqual(size == 0 ? 4 : 1, calls);
        }
    }

    [DataTestMethod]
    [DataRow("Custom")]
    [DataRow("Retired")]
    public void MixedRunnersRecoverAndRoundTrip(string selected)
    {
        using var temp = new TempFolder();
        var root = temp.Directory;
        var old = AppPathHelper.Instance;
        try
        {
            AppPathHelper.Instance = new AppPathHelper(root.FullName, root.FullName);
            var folder = AppPathHelper.Instance.ProtocolRunnerDirPath;
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "SSH.json");
            File.WriteAllText(path, $$"""
                {"SelectedRunnerName":"{{selected}}","Runners":[
                  {"$type":"ExternalRunner","Name":"First","Arguments":"one %HOSTNAME%","EnvironmentVariables":[{"Key":"example","Value":"%PORT%"}]},
                  {"$type":"PuttyRunner","Name":"Retired"}, 42, null,
                  {"$type":"ExternalRunner","Name":"Broken","EnvironmentVariables":42},
                  {"$type":"ExternalRunnerForSSH","Name":"Custom","ArgumentsForPrivateKey":"key %SSH_PRIVATE_KEY_PATH%"}]}
                """);
            var service = new ProtocolConfigurationService();
            var settings = service.ProtocolConfigs["SSH"];
            Assert.AreEqual(selected == "Custom" ? selected : settings.Runners[0].Name, settings.SelectedRunnerName);
            CollectionAssert.AreEqual(new[] { "First", "Custom" }, settings.Runners.Skip(1).Select(x => x.Name).ToArray());
            service.Save();
            var saved = ProtocolConfigurationService.LoadConfig(folder, "ssh")!;
            Assert.AreEqual(settings.SelectedRunnerName, saved.SelectedRunnerName);
            Assert.IsTrue(saved.Runners.All(x => x.OwnerProtocolName == "SSH"));
            Assert.AreEqual("one %1RM_HOSTNAME%", ((ExternalRunner)saved.Runners[1]).Arguments);
            Assert.AreEqual("%1RM_PORT%", ((ExternalRunner)saved.Runners[1]).EnvironmentVariables.Single().Value);
            Assert.AreEqual("key %1RM_PRIVATE_KEY_PATH%", ((ExternalRunnerForSSH)saved.Runners[2]).ArgumentsForPrivateKey);
            File.WriteAllText(path, """{"Runners":[{"$type":"KittyRunner"}]}""");
            Assert.IsNull(ProtocolConfigurationService.LoadConfig(folder, "SSH"));
            File.WriteAllText(path, "{");
            Assert.IsNull(ProtocolConfigurationService.LoadConfig(folder, "SSH"));
        }
        finally { AppPathHelper.Instance = old; }
    }

    private sealed class RunnerPage : ExternalRunnerSettingsBase { }

    [TestMethod]
    public void RunnerPageSavesOnceAndDetachesOnUnloadAndDataContextChange() => WpfTestHost.Run(() =>
    {
        var ssh = new ExternalRunnerForSSH("sample", "SFTP");
        var plain = new ExternalRunner("sample", "FTP");
        int saves = 0;
        using var vm = new ExternalSshRunnerSettingsViewModel(ssh, () => saves++);
        using var other = new ExternalRunnerSettingsViewModel(plain, () => saves++);
        var page = new RunnerPage { DataContext = vm };
        void Load() => page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        Load();
        Load();
        ssh.ExePath = "WinSCP.exe";
        Assert.AreEqual(1, saves);
        StringAssert.Contains(ssh.Arguments, "sftp://");
        StringAssert.Contains(ssh.ArgumentsForPrivateKey, "privatekey");
        ssh.ArgumentsForPrivateKey = "custom";
        ssh.Arguments = "plain";
        Assert.AreEqual(3, saves);
        page.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        ssh.Arguments = "hidden";
        Assert.AreEqual(3, saves);
        Load();
        ssh.ExePath = "";
        Assert.AreEqual(4, saves);
        page.DataContext = other;
        Load();
        ssh.Arguments = "detached";
        plain.Arguments = "changed";
        Assert.AreEqual(5, saves);
        ((IDisposable)other).Dispose();
        plain.Arguments = "after disposal";
        Assert.AreEqual(5, saves);
    });

    private sealed class MysqlPage(DataSourceViewModel owner) : MysqlSettingViewModel(owner)
    {
        public override void RequestClose(bool? dialogResult = null) => Assert.AreEqual(true, dialogResult);
    }

    private sealed class PgsqlPage(DataSourceViewModel owner, PgsqlSource source) : PgsqlSettingViewModel(owner, source)
    {
        public override void RequestClose(bool? dialogResult = null) { }
    }

    [TestMethod]
    public void NetworkDialogSavesToTheRightObjectAndCancelLeavesOriginalUntouched()
    {
        _1RM.Utils.UnSafeStringEncipher.Init("RemoteX.UnitTests.NonProduction");
        var owner = (DataSourceViewModel)RuntimeHelpers.GetUninitializedObject(typeof(DataSourceViewModel));
        owner.SourceConfigs = new();
        var mysql = new MysqlPage(owner)
        {
            Name = " sample ", Host = " example.invalid ", UserName = " user ",
            DatabaseName = " test ", Password = " sample ", Port = "12345"
        };
        mysql.CmdSave.Execute();
        Assert.AreEqual("sample", mysql.New.DataSourceName);
        Assert.AreEqual("example.invalid", mysql.New.Host);
        Assert.AreEqual(12345, mysql.New.Port);
        Assert.AreEqual("test", mysql.New.DatabaseName);
        Assert.AreEqual("user", mysql.New.UserName);
        Assert.AreEqual(" sample ", mysql.New.Password);
        Assert.IsFalse(JsonConvert.SerializeObject(mysql.New).Contains(" sample "));

        var original = new PgsqlSource { DataSourceName = "demo", UserName = "user", Password = "initial" };
        var pg = new PgsqlPage(owner, original);
        Assert.AreEqual("initial", pg.Password);
        pg.Password = "changed";
        pg.CmdCancel.Execute();
        Assert.AreEqual("initial", original.Password);
        pg = new PgsqlPage(owner, original) { Port = "65535", Password = "changed" };
        pg.CmdSave.Execute();
        Assert.AreEqual("changed", original.Password);
        Assert.AreEqual(65535, original.Port);
    }

    [TestMethod]
    public void BothNetworkDialogsValidatePortBeforeSaveAndTest()
    {
        var parent = (DataSourceViewModel)RuntimeHelpers.GetUninitializedObject(typeof(DataSourceViewModel));
        parent.SourceConfigs = new();
        var mysql = new MysqlSettingViewModel(parent) { Name = "Demo", UserName = "test", Password = "demo" };
        var pgsql = new PgsqlSettingViewModel(parent) { Name = "Demo", UserName = "test", Password = "demo" };
        Assert.AreEqual("3306", mysql.Port);
        Assert.AreEqual("5432", pgsql.Port);
        foreach (var port in new[] { "", "-1", "0", "1", "65535", "65536", "invalid" })
        {
            mysql.Port = pgsql.Port = port;
            bool valid = port is "1" or "65535";
            Assert.AreEqual(valid, mysql.CanSave(), port);
            Assert.AreEqual(valid, pgsql.CanSave(), port);
            Assert.AreEqual(valid, mysql.CmdTestConnection.CanExecute(null), port);
            Assert.AreEqual(valid, pgsql.CmdTestConnection.CanExecute(null), port);
        }
    }
}
