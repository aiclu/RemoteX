using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using _1RM.Service.DataSource;
using _1RM.Service.RustFtp;
using System.Linq;
using _1RM.Service;
using _1RM.Model.Protocol;
using _1RM.Model.Protocol.Base;
using _1RM.Service.DataSource.DAO;
using _1RM.Service.DataSource.DAO.Dapper;
using _1RM.Utils;
using Shawn.Utils.WpfResources.Theme.Styles;
using _1RM.View.Host;
using _1RM.View.Host.ProtocolHosts;
using _1RM.View.Settings;
using System.Windows;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using _1RM.Model;
using _1RM;
using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace Tests.Service;

[TestClass, DoNotParallelize]
public class UpstreamRegressionTests
{
    private static void WithServices(Action run)
    {
        var previous = IoC.GetByType;
        var paths = AppPathHelper.Instance;
        try
        {
            TestInit.Init();
            var get = IoC.GetByType;
            var data = (GlobalData)RuntimeHelpers.GetUninitializedObject(typeof(GlobalData));
            data.VmItemList = new();
            var settings = (SettingsPageViewModel)RuntimeHelpers.GetUninitializedObject(typeof(SettingsPageViewModel));
            IoC.GetByType = (t, k) => t == typeof(GlobalData) ? data : t == typeof(SettingsPageViewModel) ? settings : get(t, k);
            UnSafeStringEncipher.Init("RemoteX.UnitTests.NonProduction");
            run();
        }
        finally
        {
            IoC.GetByType = previous;
            AppPathHelper.Instance = paths;
        }
    }

    private static void Success(Result result) => Assert.IsTrue(result.IsSuccess, result.ErrorInfo);

    private static void WithDatabase(Action<DapperDatabase> run) => WithServices(() =>
    {
        var db = new DapperDatabase("InMemory", DatabaseType.Sqlite);
        try
        {
            Success(db.OpenNewConnection("Data Source=:memory:;Version=3;Pooling=False;"));
            Success(db.InitTables());
            run(db);
        }
        finally { db.CloseConnection(); }
    });

    [TestMethod]
    public void ManualAlternateCanSwitchAuthenticationInBothDirections() => WithServices(() =>
    {
        foreach (var p in new ProtocolBaseWithAddressPortUserPwd[] { new SSH(), new SFTP() })
        {
            p.Password = "initial";
            p.IsAutoAlternateAddressSwitching = false;
            p.IsPingBeforeConnect = false;
            p.AlternateCredentials.Add(new Credential { Name = "Key", PrivateKeyPath = "alternate.test" });
            p.AlternateCredentials.Add(new Credential { Name = "Password", Password = "other" });
            foreach (var primary in new[] { "", "primary.test" })
            {
                p.PrivateKey = primary;
                p.SetCredential(SessionControlService.GetCredential(p, "Key").GetAwaiter().GetResult()!, true);
                Assert.AreEqual("alternate.test", p.PrivateKey);
                Assert.AreEqual("", p.Password);
                Assert.AreEqual(true, p.UsePrivateKeyForConnect);
                p.SetCredential(SessionControlService.GetCredential(p, "Password").GetAwaiter().GetResult()!, true);
                Assert.AreEqual("other", p.Password);
                Assert.AreEqual("", p.PrivateKey);
                Assert.AreEqual(false, p.UsePrivateKeyForConnect);
            }
        }
    });

    [TestMethod]
    public void LegacyCredentialsSurviveBothFieldOrdersAndDatabaseRoundTrip() => WithDatabase(db =>
    {
        foreach (var json in new[]
        {
            """{"PrivateKey":"sample.test","Password":"demo","UsePrivateKeyForConnect":true}""",
            """{"UsePrivateKeyForConnect":false,"Password":"demo","PrivateKey":"sample.test"}"""
        })
        {
            ProtocolBase p = new SSH().CreateFromJsonString(json)!;
            p.DisplayName = "sample";
            p.EncryptToDatabaseLevel();
            Success(db.AddServer(ref p));
        }
        var saved = db.GetServers();
        Success(saved);
        Assert.AreEqual(2, saved.Items.Count);
        foreach (var ssh in saved.Items.Cast<SSH>())
        {
            ssh.DecryptToConnectLevel();
            Assert.AreEqual("sample.test", ssh.PrivateKey);
            Assert.AreEqual("demo", ssh.Password);
        }
        Assert.AreEqual(1, saved.Items.Cast<SSH>().Count(x => x.UsePrivateKeyForConnect == true));
    });

    [TestMethod]
    public void BatchNamesAvoidBothDatabaseAndPendingNamesAndReuseSameSecret() => WithDatabase(db =>
    {
        var existing = new Credential { Name = "Demo(2)", UserName = "existing" };
        Success(db.AddCredential(ref existing));
        var servers = new[]
        {
            new RDP { InheritedCredentialName = "Demo", UserName = "one", DisplayName = "A" },
            new RDP { InheritedCredentialName = "Demo", UserName = "two", DisplayName = "B" },
            new RDP { InheritedCredentialName = "Alias", UserName = "two", DisplayName = "C" },
            new RDP { InheritedCredentialName = "Other", UserName = "existing", DisplayName = "D" }
        };
        Success(db.AddServer(servers));
        CollectionAssert.AreEqual(new[] { "Demo", "Demo(3)", "Demo(3)", "Demo(2)" },
            servers.Select(p => p.InheritedCredentialName).ToArray());
        Assert.AreEqual(3, db.GetCredentials().Items.Count);
    });

    [TestMethod]
    public void RelatedObjectsOnlyChangeAfterEntireTransactionCommits() => WithDatabase(db =>
    {
        var original = new Credential { Name = "Demo", UserName = "before" };
        Success(db.AddCredential(ref original));
        original.Name = "Before";
        Success(db.UpdateCredential(original));
        ProtocolBase linked = new RDP { DisplayName = "linked", InheritedCredentialName = "Before", UserName = "before" };
        Success(db.AddServer(ref linked));
        var missing = new RDP { Id = "absent", InheritedCredentialName = "Before", UserName = "before" };
        original.Name = "Edited";
        original.UserName = "after";
        Assert.IsFalse(db.UpdateCredential(original, [(RDP)linked, missing]).IsSuccess);
        Assert.AreEqual("Before", db.GetCredentials().Items.Single().Name);
        Assert.AreEqual("before", ((RDP)db.GetServers().Items.Single()).UserName);
        Assert.AreEqual("before", ((RDP)linked).UserName);
        Assert.AreEqual("Before", missing.InheritedCredentialName);
        Success(db.UpdateCredential(original, [(RDP)linked]));
        Assert.AreEqual("Edited", ((RDP)linked).InheritedCredentialName);
        Assert.AreEqual("after", ((RDP)db.GetServers().Items.Single()).UserName);
    });

    [TestMethod]
    public void ImportKeepsBothConnectionAndVaultEncrypted() => WithDatabase(db =>
    {
        var servers = new ProtocolBaseWithAddressPortUserPwd[]
        {
            new SSH { DisplayName = "A", InheritedCredentialName = "SSH", PrivateKey = "private.test" },
            new SFTP { DisplayName = "B", InheritedCredentialName = "SFTP", Password = "sample-password" }
        };
        foreach (var server in servers) server.EncryptToDatabaseLevel();
        Success(db.AddServer(servers));

        var saved = db.GetServers().Items.Cast<ProtocolBaseWithAddressPortUserPwd>().ToArray();
        var vault = db.GetCredentials().Items;
        Assert.AreEqual(2, saved.Length);
        Assert.AreEqual(2, vault.Count);
        foreach (var source in servers)
        {
            var row = saved.Single(x => x.DisplayName == source.DisplayName);
            var credential = vault.Single(x => x.Name == source.InheritedCredentialName);
            Assert.AreNotEqual("sample-password", row.Password);
            Assert.AreNotEqual("private.test", row.PrivateKey);
            Assert.AreNotEqual("sample-password", credential.Password);
            Assert.AreNotEqual("private.test", credential.PrivateKeyPath);
            row.DecryptToConnectLevel();
            credential.DecryptToConnectLevel();
            Assert.AreEqual(source is SSH ? "private.test" : "", row.PrivateKey);
            Assert.AreEqual(source is SFTP ? "sample-password" : "", row.Password);
            Assert.AreEqual(row.PrivateKey, credential.PrivateKeyPath);
            Assert.AreEqual(row.Password, credential.Password);
        }
    });

    [TestMethod]
    public void DeletingCredentialOnlyUnlinksServersOnCommit() => WithDatabase(db =>
    {
        var original = new Credential { Name = "Demo", UserName = "before" };
        Success(db.AddCredential(ref original));
        ProtocolBase row = new RDP { DisplayName = "linked", InheritedCredentialName = "Demo", UserName = "before" };
        Success(db.AddServer(ref row));
        var linked = (RDP)row;
        var missing = new RDP { Id = "absent", InheritedCredentialName = "Demo" };
        Assert.IsFalse(db.DeleteCredential(["Demo"], [linked, missing]).IsSuccess);
        Assert.AreEqual("Demo", db.GetCredentials().Items.Single().Name);
        Assert.AreEqual("Demo", ((RDP)db.GetServers().Items.Single()).InheritedCredentialName);
        Assert.AreEqual("Demo", linked.InheritedCredentialName);
        Assert.AreEqual("Demo", missing.InheritedCredentialName);

        Success(db.DeleteCredential(["Demo"], [linked]));
        Assert.AreEqual(0, db.GetCredentials().Items.Count);
        Assert.AreEqual("", linked.InheritedCredentialName);
        Assert.AreEqual("", ((RDP)db.GetServers().Items.Single()).InheritedCredentialName);
        Assert.AreEqual("before", linked.UserName);
    });

    private sealed class FakeTransfer : IDisposable
    {
        public int Disposals;
        public void Dispose() => System.Threading.Interlocked.Increment(ref Disposals);
    }

    [TestMethod]
    public async Task PendingAndEstablishedTransfersReleaseExactlyOnce()
    {
        for (var i = 0; i < 100; i++)
        {
            var pending = new TaskCompletionSource<FakeTransfer>(TaskCreationOptions.RunContinuationsAsynchronously);
            var connection = new TransferConnection<FakeTransfer>(pending.Task);
            var session = new FakeTransfer();
            if (i % 2 == 0)
            {
                pending.SetResult(session);
                Assert.AreSame(session, await connection.GetAsync());
            }
            var release = connection.ReleaseAsync();
            pending.TrySetResult(session);
            await Task.WhenAll(release, connection.ReleaseAsync()).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.IsFalse(connection.IsConnected);
            Assert.IsNull(await connection.GetAsync());
            Assert.AreEqual(1, session.Disposals);
        }
    }

    private sealed class CompositionException(int code, string stack) : COMException("test", code)
    {
        public override string StackTrace => stack;
    }

    [TestMethod]
    public void OnlyChromeCompositionLossIsSuppressed()
    {
        const int disabled = unchecked((int)0x80263001);
        Assert.IsTrue(Bootstrapper.IsTransientDwmCompositionError(new CompositionException(disabled, "System.Windows.Shell.WindowChromeWorker._ExtendGlassFrame()")));
        Assert.IsTrue(Bootstrapper.IsTransientDwmCompositionError(new CompositionException(disabled, "MS.Win32.UnsafeNativeMethods.DwmExtendFrameIntoClientArea()")));
        Assert.IsFalse(Bootstrapper.IsTransientDwmCompositionError(new CompositionException(disabled, "SomeApplication.Run()")));
        Assert.IsFalse(Bootstrapper.IsTransientDwmCompositionError(new CompositionException(-1, "WindowChromeWorker")));
        Assert.IsFalse(Bootstrapper.IsTransientDwmCompositionError(new InvalidOperationException()));
    }

    [TestMethod]
    public async Task ConnectionErrorsAfterAwaitAreObservedButCancellationIsQuiet()
    {
        Exception? reported = null;
        var error = new InvalidOperationException();
        await SessionControlService.RunConnectionRequestAsync(async () =>
        {
            await Task.Yield();
            throw error;
        }, ex => reported = ex);
        Assert.AreSame(error, reported);
        reported = null;
        await SessionControlService.RunConnectionRequestAsync(() => throw new OperationCanceledException(), ex => reported = ex);
        Assert.IsNull(reported);
    }

    private sealed class TestWindow : WindowBase
    {
        public void CancelClose()
        {
            Closing += (_, e) => e.Cancel = true;
            OnClosing(new CancelEventArgs());
        }
    }

    [TestMethod]
    public void CancelledWindowCanBeReused() => WpfTestHost.Run(() =>
    {
        var window = new TestWindow();
        window.CancelClose();
        Assert.IsFalse(window.IsClosing);
        Assert.IsFalse(window.IsClosed);
    });

    private sealed class StubHost(string id = "test") : HostBase(new RDP { DisplayName = "Dummy", Id = id })
    {
        public int CloseCount { get; private set; }
        public override void Close()
        {
            Dispatcher.VerifyAccess();
            CloseCount++;
            base.Close();
        }
        public override void Conn() => throw new NotSupportedException();
        public override void ReConn() => throw new NotSupportedException();
        public override IntPtr GetHostHwnd() => IntPtr.Zero;
        public override ProtocolHostType GetProtocolHostType() => ProtocolHostType.Native;
    }

    [TestMethod]
    public async Task ConcurrentCloseRequestsOnlyCloseTheOriginalHostOnce()
    {
        SessionControlService service = null!;
        StubHost first = null!, replacement = null!;
        Task pending = null!;
        WpfTestHost.Run(() => WithServices(() =>
        {
            service = new SessionControlService(IoC.Get<DataSourceService>(), IoC.Get<ConfigurationService>(), IoC.Get<GlobalData>());
            first = new StubHost("first");
            var old = new StubHost("reused");
            replacement = new StubHost("reused");
            service.ConnectionId2Hosts.TryAdd(first.ConnectionId, first);
            ((RDP)first.ProtocolServer).Address = "changed.invalid";
            service.ConnectionId2Hosts.TryAdd(old.ConnectionId, old);
            pending = service.CloseHostsAsync([old.ConnectionId]);
            service.ConnectionId2Hosts[replacement.ConnectionId] = replacement;
        }));
        try
        {
            var closes = Enumerable.Range(0, 32).Select(_ => Task.Run(() => service.CloseHostsAsync([first.ConnectionId])));
            await Task.WhenAll(closes.Append(pending)).WaitAsync(TimeSpan.FromSeconds(5));
            WpfTestHost.Run(() =>
            {
                Assert.AreEqual(1, first.CloseCount);
                Assert.AreEqual(0, replacement.CloseCount);
                Assert.AreSame(replacement, service.ConnectionId2Hosts[replacement.ConnectionId]);
                Assert.AreEqual(1, service.ConnectionId2Hosts.Count);
            });
        }
        finally { WpfTestHost.Run(service.Release); }
    }

    [TestMethod]
    public void FailedConnectionRemovesOnlyTheFailedTab() => WithTabResources(() =>
    {
        var service = new SessionControlService(IoC.Get<DataSourceService>(), IoC.Get<ConfigurationService>(), IoC.Get<GlobalData>());
        var window = new TabWindowView { DataContext = null };
        var sibling = new StubHost("sibling");
        var failed = new StubHost("failed");
        try
        {
            service.AddTab(window);
            service.ConnectionId2Hosts.TryAdd(sibling.ConnectionId, sibling);
            window.GetViewModel().AddItem(new TabItemViewModel(sibling, "sibling"));
            Assert.ThrowsException<NotSupportedException>(() => service.StartHostedSession(failed, window));
            Assert.IsFalse(service.ConnectionId2Hosts.ContainsKey(failed.ConnectionId));
            Assert.AreEqual(1, failed.CloseCount);
            Assert.AreSame(sibling, window.GetViewModel().Items.Single().Content);
            Assert.AreSame(window, service.GetTabByConnectionId(sibling.ConnectionId));
            Assert.AreEqual(0, sibling.CloseCount);
        }
        finally
        {
            service.Release();
            window.GetViewModel().Dispose();
        }
    });

    [TestMethod]
    public void DragablzTransfersParentToDestination() => WithTabResources(() =>
    {
        var source = new TabWindowView { DataContext = null };
        var destination = new TabWindowView { DataContext = null };
        Assert.AreEqual(40d, destination.TabablzControl.InterTabController!.ReentryGrace);
        var host = new StubHost();
        host.SetParentWindow(source);
        using var item = new TabItemViewModel(host, "Dummy");
        var target = new Dragablz.TabablzControl { ItemsSource = destination.GetViewModel().Items };
        target.AddToSource(item);
        Assert.AreSame(destination, host.ParentWindow);
        destination.GetViewModel().Dispose();
        source.GetViewModel().Dispose();
        destination.Close();
        source.Close();
    });

    private static void WithTabResources(Action run) => WpfTestHost.Run(() => WithServices(() =>
    {
        var resources = new ResourceDictionary();
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        dictionaries.Add(resources);
        try
        {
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

            run();
        }
        finally { dictionaries.Remove(resources); }
    }));
}
