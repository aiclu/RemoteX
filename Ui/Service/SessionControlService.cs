using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using _1RM.Model;
using _1RM.Model.Protocol.Base;
using _1RM.Utils;
using _1RM.View.Host;
using _1RM.View.Host.ProtocolHosts;
using Shawn.Utils;
using ProtocolHostStatus = _1RM.View.Host.ProtocolHosts.ProtocolHostStatus;
using _1RM.Service.DataSource;

namespace _1RM.Service
{
    public partial class SessionControlService
    {
        private readonly DataSourceService _sourceService;
        private readonly ConfigurationService _configurationService;
        private readonly GlobalData _appData;

        public SessionControlService(DataSourceService sourceService, ConfigurationService configurationService, GlobalData appData)
        {
            _sourceService = sourceService;
            _configurationService = configurationService;
            _appData = appData;
            GlobalEventHelper.OnRequestServerConnect += this.OnRequestOpenConnection;
            GlobalEventHelper.OnRequestQuickConnect += this.OnRequestOpenConnection;
            GlobalEventHelper.OnRequestServersConnect += this.OnRequestOpenConnection;
        }

        public void Release()
        {
            // Unsubscribe from static events to prevent memory leaks
            GlobalEventHelper.OnRequestServerConnect -= this.OnRequestOpenConnection;
            GlobalEventHelper.OnRequestQuickConnect -= this.OnRequestOpenConnection;
            GlobalEventHelper.OnRequestServersConnect -= this.OnRequestOpenConnection;

            _dispatcher.Invoke(() =>
            {
                _released = true;
                foreach (var pair in _connectionId2Hosts.ToArray())
                    CloseHost(pair.Key, pair.Value);
                CleanupProtocolsAndWindows();
            });
        }

        // Window membership and host lifecycle changes run on the WPF dispatcher.
        // A worker must never hold a lock while waiting for the dispatcher.
        private readonly System.Windows.Threading.Dispatcher _dispatcher = Application.Current.Dispatcher;
        private volatile bool _released;
        private string _lastTabToken = "";
        private readonly Dictionary<string, TabWindowView> _token2TabWindows = new();
        private readonly ConcurrentDictionary<string, HostBase> _connectionId2Hosts = new();
        private readonly Dictionary<string, FullScreenWindowView> _connectionId2FullScreenWindows = new();

        public int TabWindowCount => _dispatcher.Invoke(() => _token2TabWindows.Count);
        public ConcurrentDictionary<string, HostBase> ConnectionId2Hosts => _connectionId2Hosts;

        private void OnRequestOpenConnection(in ProtocolBase serverOrg, in string fromView, in string assignTabToken = "", in string assignRunnerName = "", in string assignCredentialName = "")
            => OnRequestOpenConnection([serverOrg], fromView, assignTabToken, assignRunnerName, assignCredentialName);

        private void OnRequestOpenConnection(IEnumerable<ProtocolBase> protocolBases, in string fromView, in string assignTabToken = "", in string assignRunnerName = "", in string assignCredentialName = "")
        {
            var servers = protocolBases.ToArray();
            var view = fromView;
            var tabToken = assignTabToken;
            var runnerName = assignRunnerName;
            var credentialName = assignCredentialName;
            _ = RunConnectionRequestAsync(async () =>
            {
                foreach (var server in servers)
                {
                    if (_released || App.ExitingFlag) return;
                    tabToken = await Connect(server, view, tabToken, runnerName, credentialName);
                }
            }, ReportConnectionFailure);
        }

        internal static async Task RunConnectionRequestAsync(Func<Task> connect, Action<Exception> report)
        {
            try
            {
                await Task.Run(connect).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                try { report(ex); }
                catch (Exception failure) { SimpleLogHelper.Error(failure); }
            }
        }

        private void ReportConnectionFailure(Exception error)
        {
            // Runner exceptions may contain command lines or credentials.
            SimpleLogHelper.Error($"Connection failed: {error.GetType().Name} (0x{error.HResult:X8}) {error.StackTrace}");
            if (_released || App.ExitingFlag || _dispatcher.HasShutdownStarted) return;
            _dispatcher.Invoke(() =>
            {
                if (!_released && !App.ExitingFlag)
                    MessageBoxHelper.ErrorAlert($"{IoC.Translate("Connect")} {IoC.Translate("Failed")}");
            });
        }

        private bool ActivateOrReConnIfServerSessionIsOpened(ProtocolBase server)
        {
            if (!server.IsOnlyOneInstance()) return false;
            var id = server.BuildConnectionId();
            return _dispatcher.Invoke(() =>
            {
                if (!_connectionId2Hosts.TryGetValue(id, out var host)) return false;
                var win = host.ParentWindow;
                if (win == null || win.IsClosed)
                {
                    CloseHost(id, host);
                    CleanupProtocolsAndWindows();
                    return false;
                }
                if (win.IsClosing) return true;
                if (win is TabWindowView tab && tab.GetViewModel().GetItem(id) is { } item)
                    tab.GetViewModel().SelectedItem = item;

                if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal;
                win.Show();
                win.ShowInTaskbar = true;
                win.Activate();
                if (host.Status == ProtocolHostStatus.Disconnected && _connectionId2Hosts.TryGetValue(id, out var current) && current == host) host.ReConn();
                return true;
            });
        }

        public void CloseProtocolHostAsync(string connectionId) => CloseProtocolHostAsync([connectionId]);

        public void CloseProtocolHostAsync(string[] connectionIds) => _ = CloseHostsAsync(connectionIds);

        internal async Task CloseHostsAsync(string[] connectionIds)
        {
            if (_released || _dispatcher.HasShutdownStarted) return;
            // Capture identities before dispatch: a single-instance session can reuse the same ID.
            var targets = new List<KeyValuePair<string, HostBase>>();
            foreach (var id in connectionIds)
                if (_connectionId2Hosts.TryGetValue(id, out var host)) targets.Add(new(id, host));

            try
            {
                await _dispatcher.InvokeAsync(() =>
                {
                    foreach (var pair in targets) CloseHost(pair.Key, pair.Value);
                    CleanupProtocolsAndWindows();
                }).Task.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_dispatcher.HasShutdownStarted) { }
            catch (Exception ex) { SimpleLogHelper.Error(ex); }
        }

        private void CloseHost(string id, HostBase expected)
        {
            _dispatcher.VerifyAccess();
            if (!_connectionId2Hosts.TryRemove(new KeyValuePair<string, HostBase>(id, expected))) return;

            expected.OnClosed -= OnRequestCloseConnection;
            expected.OnFullScreen2Window -= MoveSessionToTabWindow;
            try
            {
                foreach (var tab in _token2TabWindows.Values.ToArray())
                    if (!tab.IsClosed) tab.GetViewModel().TryRemoveItem(id);

                if (_connectionId2FullScreenWindows.TryGetValue(id, out var full) && !full.IsClosed)
                    full.ShowOrHide(null);
            }
            catch (Exception ex) { SimpleLogHelper.Error(ex); }

            try
            {
                if (expected is IDisposable disposable) disposable.Dispose();
                else expected.Close();
            }
            catch (Exception ex) { SimpleLogHelper.Error(ex); }

            var protocol = expected.ProtocolServer;
            if (!string.IsNullOrWhiteSpace(protocol.CommandAfterDisconnected))
            {
                _ = Task.Run(() =>
                {
                    try { protocol.RunScriptAfterDisconnected(); }
                    catch (Exception ex) { SimpleLogHelper.Error(ex); }
                });
            }
        }

        private void OnRequestCloseConnection(string connectionId) => CloseProtocolHostAsync(connectionId);

        public void CleanupProtocolsAndWindows()
        {
            if (!_dispatcher.CheckAccess())
            {
                _dispatcher.Invoke(CleanupProtocolsAndWindows);
                return;
            }

            // A Dragablz transfer briefly leaves a host outside both collections.
            // Only explicit close requests own the host, never an empty-window sweep.
            foreach (var (key, tab) in _token2TabWindows.ToArray())
            {
                if (!tab.IsClosed && tab.GetViewModel().Items.Count != 0) continue;
                if (_token2TabWindows.Remove(key) && !tab.IsClosing && !tab.IsClosed)
                    tab.Close();
            }
            foreach (var (key, full) in _connectionId2FullScreenWindows.ToArray())
            {
                if (!full.IsClosed && _connectionId2Hosts.ContainsKey(key)) continue;
                if (_connectionId2FullScreenWindows.Remove(key) && !full.IsClosing && !full.IsClosed)
                    full.Close();
            }
            PrintCacheCount();
        }

        private void PrintCacheCount([CallerMemberName] string callMember = "")
        {
            SimpleLogHelper.Debug($"{callMember}: Host = {_connectionId2Hosts.Count}, Full = {_connectionId2FullScreenWindows.Count}, Tab = {_token2TabWindows.Count}");
        }
    }
}
