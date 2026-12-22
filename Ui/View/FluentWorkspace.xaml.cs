using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.Win32;
using _1RM.Service;
using _1RM.Utils;

namespace _1RM.View
{
    public partial class FluentWorkspace : UserControl
    {
        public static readonly DependencyProperty IsCompactListProperty = DependencyProperty.RegisterAttached(
            "IsCompactList", typeof(bool), typeof(FluentWorkspace),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
        public static bool GetIsCompactList(DependencyObject target) => (bool)target.GetValue(IsCompactListProperty);
        public static void SetIsCompactList(DependencyObject target, bool value) => target.SetValue(IsCompactListProperty, value);
        public static readonly DependencyProperty IsCompactProperty = DependencyProperty.RegisterAttached(
            "IsCompact", typeof(bool), typeof(FluentWorkspace),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
        public static bool GetIsCompact(DependencyObject target) => (bool)target.GetValue(IsCompactProperty);
        public static void SetIsCompact(DependencyObject target, bool value) => target.SetValue(IsCompactProperty, value);

        private MainWindowViewModel? _vm;
        private ServerView.ServerPageViewModelBase? _tagPage;
        private FluentTagView? _tagView;
        private bool _listening;
        private const double AutoCollapseWidth = 560;
        private bool _sidebarCollapsed;
        private bool _autoCollapsed;
        private double _lastHomeWidth;

        public FluentWorkspace()
        {
            InitializeComponent();
            Tags.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnTagClick));
            PreviewKeyDown += OnWorkspaceKeyDown;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            DataContextChanged += (_, _) => { if (IsLoaded) { Detach(); Attach(); Refresh(); } };
            SizeChanged += (_, _) => RefreshLayout();
            IsVisibleChanged += (_, _) =>
            {
                if (IsVisible && IsHomeVisible) RefreshLayout();
            };
        }

        private void OnLoaded(object sender, RoutedEventArgs e) { Attach(); Refresh(); }
        private void OnUnloaded(object sender, RoutedEventArgs e) => Detach();
        private void Attach()
        {
            if (_listening) return;
            _vm = DataContext as MainWindowViewModel;
            _sidebarCollapsed = _vm?.ConfigurationService.General.SidebarCollapsed == true;
            if (_vm != null) _vm.PropertyChanged += OnVmChanged;
            IoC.Get<FluentAppearanceService>().Changed += OnAppearanceChanged;
            _listening = true;
        }
        private void Detach()
        {
            DetachTags();
            if (!_listening) return;
            if (_vm != null) _vm.PropertyChanged -= OnVmChanged;
            IoC.Get<FluentAppearanceService>().Changed -= OnAppearanceChanged;
            _vm = null;
            _listening = false;
        }
        private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(MainWindowViewModel.FluentTheme)
                or nameof(MainWindowViewModel.CurrentView) or nameof(MainWindowViewModel.IsShownList))
                Refresh();
            if (e.PropertyName == nameof(MainWindowViewModel.ActiveServerViewModel)) RefreshTags();
        }
        private void DetachTags()
        {
            CloseTagPanel();
            if (_tagPage != null) _tagPage.PropertyChanged -= OnTagPageChanged;
            _tagPage = null;
            Tags.ItemsSource = null;
            _tagView?.Dispose();
            _tagView = null;
        }
        private void RefreshTags()
        {
            var page = IsHomeVisible ? _vm?.ActiveServerViewModel : null;
            if (ReferenceEquals(page, _tagPage) && _tagView != null &&
                ReferenceEquals(_tagView.View.SourceCollection, page?.HeaderTags)) return;
            DetachTags();
            _tagPage = page;
            if (page == null) return;
            page.PropertyChanged += OnTagPageChanged;
            _tagView = new FluentTagView(page.HeaderTags);
            Tags.ItemsSource = _tagView.View;
        }
        private void OnTagPageChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ServerView.ServerPageViewModelBase.HeaderTags))
            {
                if (Dispatcher.CheckAccess()) RefreshTags();
                else QueueRefresh();
            }
        }
        private void OnAppearanceChanged(object? sender, EventArgs e) => QueueRefresh();
        private void QueueRefresh()
        {
            if (!Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(new Action(() => { if (_listening) Refresh(); }));
        }
        private bool IsHomeVisible => _vm?.IsShownList == true;

        private void Refresh()
        {
            if (!Dispatcher.CheckAccess()) { QueueRefresh(); return; }
            IoC.Get<FluentAppearanceService>().ApplyPalette(Resources);
            RefreshTags();

            SetIsCompactList(ServerPresenter, IsHomeVisible && _vm?.CurrentView == EnumServerViewStatus.List);
            RefreshLayout();
        }

        private void RefreshLayout()
        {
            ApplyHomeLayout(IsHomeVisible, ActualWidth);
        }

        internal void ApplyHomeLayout(bool enabled, double width)
        {
            // IsShownList can change before the collapsed workspace is arranged again.
            // Restoring the same window size need not raise SizeChanged.
            if (enabled && width > 0) _lastHomeWidth = width;
            else width = _lastHomeWidth;
            _autoCollapsed = width < AutoCollapseWidth;
            var compact = _autoCollapsed || _sidebarCollapsed;
            var contentWidth = width - (compact ? 56 : 176);
            SetIsCompact(Search, contentWidth < 544);
            SetIsCompact(ServerPresenter, contentWidth < 594);
            NavColumn.Width = new GridLength(enabled ? (compact ? 56 : 176) : 0);
            Sidebar.Visibility = Toolbar.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            foreach (var label in new[] { ConnectionsLabel, SettingsLabel, AboutLabel, AppearanceLabel, CollapseLabel })
                label.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            SidebarToggle.Visibility = _autoCollapsed ? Visibility.Collapsed : Visibility.Visible;
            SidebarToggle.SetResourceReference(ToolTipProperty, compact ? "ExpandSidebar" : "CollapseSidebar");
            SidebarChevron.Text = compact ? "\uE76C" : "\uE76B";
            TagLauncher.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
            if (!enabled || !compact) CloseTagPanel();
            // Keep the same virtualized list and workspace ancestor for all tag commands.
            var slot = compact ? OverlayTagSlot : TagSlot;
            if (Tags.Parent != slot)
            {
                ((Panel)Tags.Parent).Children.Remove(Tags);
                slot.Children.Add(Tags);
            }
            ListSurface.Margin = enabled ? new Thickness(12, 4, 12, 8) : new Thickness(0);
        }

        private void ToggleSidebar(object sender, RoutedEventArgs e)
        {
            if (_autoCollapsed) return;
            _sidebarCollapsed = !_sidebarCollapsed;
            if (_vm != null)
            {
                _vm.ConfigurationService.General.SidebarCollapsed = _sidebarCollapsed;
                _vm.ConfigurationService.Save();
            }
            ApplyHomeLayout(true, ActualWidth);
        }

        private void ToggleTagPanel(object sender, RoutedEventArgs e)
        {
            if (TagOverlay.Visibility == Visibility.Visible)
            {
                CloseTagPanel();
                TagLauncher.Focus();
                return;
            }
            TagOverlay.Visibility = Visibility.Visible;
            TagOverlay.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }

        private void CloseTagPanel() => TagOverlay.Visibility = Visibility.Collapsed;

        private void DismissTags(object sender, MouseButtonEventArgs e)
        {
            CloseTagPanel();
            e.Handled = true;
        }

        private void OnTagClick(object sender, RoutedEventArgs e)
        {
            if (sender == AllConnectionsNavigation ||
                (e.OriginalSource is Button && (Keyboard.Modifiers & ModifierKeys.Control) == 0))
                CloseTagPanel();
        }

        private void OnWorkspaceKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || TagOverlay.Visibility != Visibility.Visible) return;
            CloseTagPanel();
            TagLauncher.Focus();
            e.Handled = true;
        }

        private void OpenMenu(object sender, RoutedEventArgs e)
        {
            if (sender is Button { ContextMenu: { } menu } button)
            {
                menu.DataContext = DataContext;
                menu.PlacementTarget = button;
                menu.Placement = PlacementMode.Bottom;
                menu.SetResourceReference(Control.BackgroundProperty, "FluentSurface");
                menu.SetResourceReference(Control.ForegroundProperty, "FluentText");
                // Popup resource lookup does not inherit the visual parent's local palette.
                foreach (var key in new[] { "FluentSurface", "FluentText", "FluentAccent", "FluentMuted", "FluentHover", "FluentStroke" })
                    menu.Resources[key] = Resources[key];
                menu.IsOpen = true;
            }
        }

        private void TagMenuOpened(object sender, RoutedEventArgs e)
        {
            if (sender is not ContextMenu menu) return;
            // Context menus live outside the sidebar's visual tree.
            foreach (var key in new[] { "FluentSurface", "FluentText", "FluentAccent", "FluentMuted", "FluentHover", "FluentStroke" })
                menu.Resources[key] = Resources[key];
        }

        private void SearchKeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || _vm == null) return;
            var filter = TagAndKeywordEncodeHelper.DecodeKeyword(_vm.MainFilterString);
            _vm.SetMainFilterString(filter.KeyWords.Count == 0 ? null : filter.TagFilterList, null);
        }
    }
}
