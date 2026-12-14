using System;
using System.Linq;
using _1RM.View.Host;
using _1RM.View.Host.ProtocolHosts;
using Shawn.Utils.Wpf;

namespace _1RM.Service
{
    public partial class SessionControlService
    {
        public void AddTab(TabWindowView tab)
        {
            _dispatcher.VerifyAccess();
            _token2TabWindows.Add(tab.Token, tab);
            tab.Activated += (_, _) => _lastTabToken = tab.Token;
            tab.Closed += (_, _) => _token2TabWindows.Remove(tab.Token);
        }

        private FullScreenWindowView MoveToExistedFullScreenWindow(HostBase host, TabWindowView? fromTab)
        {
            // restore from tab to full
            var full = _connectionId2FullScreenWindows[host.ConnectionId];
            full.LastTabToken = "";
            // full screen placement
            if (fromTab != null)
            {
                var screenEx = ScreenInfoEx.GetCurrentScreen(fromTab);
                full.Top = screenEx.VirtualWorkingAreaCenter.Y - full.Height / 2;
                full.Left = screenEx.VirtualWorkingAreaCenter.X - full.Width / 2;
                full.LastTabToken = fromTab.Token;
            }
            full.ShowOrHide(host);
            return full;
        }

        private FullScreenWindowView MoveToNewFullScreenWindow(HostBase host, TabWindowView? fromTab)
        {
            // first time to full
            var full = FullScreenWindowView.Create(fromTab?.Token ?? "", host, fromTab);
            full.ShowOrHide(host);
            _connectionId2FullScreenWindows.TryAdd(host.ConnectionId, full);
            return full;
        }

        public void MoveSessionToFullScreen(string connectionId)
        {
            if (!_dispatcher.CheckAccess())
            {
                _dispatcher.Invoke(() => MoveSessionToFullScreen(connectionId));
                return;
            }
            if (!_connectionId2Hosts.TryGetValue(connectionId, out var host)) return;
            var tab = GetTabByConnectionId(connectionId);
            if (tab != null)
            {
                if (!tab.IsLoaded || tab.IsClosing) return;
                tab.GetViewModel().TryRemoveItem(connectionId);
            }

            if (_connectionId2FullScreenWindows.ContainsKey(connectionId))
                MoveToExistedFullScreenWindow(host, tab);
            else
                MoveToNewFullScreenWindow(host, tab);
            CleanupProtocolsAndWindows();
        }

        public void MoveSessionToTabWindow(string connectionId)
        {
            if (!_dispatcher.CheckAccess())
            {
                _dispatcher.Invoke(() => MoveSessionToTabWindow(connectionId));
                return;
            }
            if (!_connectionId2Hosts.TryGetValue(connectionId, out var host)) return;
            var full = host.ParentWindow as FullScreenWindowView;
            if (full == null || !full.IsLoaded || full.IsClosing) return;
            var tab = GetOrCreateTabWindow(full.LastTabToken);
            // Keep the hidden full-screen host for RDP's connection bar on the next switch.
            full.ShowOrHide(null);
            var vm = tab.GetViewModel();
            if (vm.GetItem(connectionId) is { } existing)
                vm.SelectedItem = existing;
            else
                vm.AddItem(new TabItemViewModel(host, host.ProtocolServer.DisplayName));
            tab.Activate();
            PrintCacheCount();
        }

        private TabWindowView GetOrCreateTabWindow(string assignTabToken = "")
        {
            _dispatcher.VerifyAccess();
            var token = string.IsNullOrEmpty(assignTabToken) ? _lastTabToken : assignTabToken;
            _token2TabWindows.TryGetValue(token, out var tab);
            if (tab is { IsClosing: false, IsClosed: false }) return tab;
            if (string.IsNullOrEmpty(assignTabToken))
            {
                tab = _token2TabWindows.Values.LastOrDefault(w => !w.IsClosing && !w.IsClosed);
                if (tab != null) return tab;
            }

            tab = new TabWindowView();
            AddTab(tab);
            tab.Show();
            tab.ShowInTaskbar = true;
            _lastTabToken = tab.Token;
            return tab;
        }

        public TabWindowView? GetTabByConnectionId(string connectionId)
            => _dispatcher.Invoke(() => _token2TabWindows.Values.FirstOrDefault(
                tab => !tab.IsClosed && tab.GetViewModel().GetItem(connectionId) != null));
    }
}
