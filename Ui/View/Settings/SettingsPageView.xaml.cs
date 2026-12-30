using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using static _1RM.View.EnumMainWindowPage;

namespace _1RM.View.Settings;

public partial class SettingsPageView : UserControl
{
    // Search only localized, static UI text. Never instantiate all six pages or index user data.
    private record Entry(EnumMainWindowPage Page, string TitleKey, string Anchor, params string[] RelatedKeys);
    private record Match(Entry Entry, string Category, string Title, string Glyph, string? Protocol);

    private static readonly string[] RunnerProtocols = ["SSH", "SFTP", "FTP", "VNC", "Telnet", "Serial"];

    private static readonly Entry[] Index =
    {
        new(SettingsGeneral, "Language", "LanguageChoice", "SettingsLanguageLink"),
        new(SettingsGeneral, "SettingsStartup", "StartupOption", "SettingsStartupHint"),
        new(SettingsGeneral, "Close button behavior", "CloseBehavior", "SettingsCloseHint", "Minimize to system tray", "Exit"),
        new(SettingsGeneral, "SettingsProtect", "Protection", "SettingsProtectHint"),
        new(SettingsGeneral, "SettingsSessionConfirm", "SessionConfirmation", "Confirm before closing"),
        new(SettingsGeneral, "SettingsSessionIcon", "SessionIcon", "Show current session icon instead of the app icon when connected"),
        new(SettingsGeneral, "SettingsTabClose", "TabClose", "Place the close button on the left side to prevent accidental touches"),
        new(SettingsGeneral, "SettingsRdpFocus", "RdpFocus", "Set focus to local desktop when the mouse is moved out of RDP desktop"),
        new(SettingsGeneral, "SettingsCopyPort", "CopyPort", "SettingsCopyPortHint"),
        new(SettingsGeneral, "SettingsCopySelection", "TerminalClipboard", "SettingsCopySelectionHint", "SSH"),
        new(SettingsGeneral, "system_options_general_log_file_path", "LogFile", "open_log_folder"),
        new(SettingsGeneral, "SettingsLogLevel", "LogVerbosity", "SettingsLogHint"),
        new(SettingsGeneral, "SettingsUpdate", "Updates", "SettingsUpdateHint", "SettingsScoopHint"),
        new(SettingsLauncher, "SettingsLauncherEnable", "LauncherEnable", "SettingsLauncherHint"),
        new(SettingsLauncher, "system_options_quick_launcher_hotkey", "Shortcut", "SettingsHotkeyHint"),
        new(SettingsLauncher, "Show credentials info", "Accounts", "SettingsAccountHint"),
        new(SettingsLauncher, "system_options_quick_match_providers", "Matching", "SettingsMatcherHint",
            "SettingsMatcherDirect", "SettingsMatcherInitials", "SettingsMatcherDiscrete", "SettingsMatcherPinyinInitials", "SettingsMatcherPinyin"),
        new(SettingsLauncher, "SettingsHistory", "History", "SettingsHistoryHint", "Quick Connect"),
        new(SettingsData, "system_options_data_security_database", "", "SettingsDatabaseHint", "SettingsSharing", "SettingsDatabaseHelp", "MySQL", "PostgreSQL", "SQLite"),
        new(SettingsCredentialVault, "Credentials Vault", "", "SettingsVaultHint", "Password", "Private key", "User"),
        new(SettingsTheme, "FluentAppearance", "AppearanceMode", "SettingsAppearanceHint", "FluentSystem", "FluentLight", "FluentDark"),
        new(SettingsTheme, "Font", "Typeface", "SettingsFontHint"),
        new(SettingsTheme, "Font size", "TextSize", "SettingsSizeHint"),
        new(SettingsRunners, "DefaultRunnerLabel", "ProtocolSelector", ["SettingsRunnerHint", .. RunnerProtocols])
    };

    public SettingsPageView() => InitializeComponent();

    private IEnumerable<Match> FindMatches(string query)
    {
        string Localize(string key) => TryFindResource(key)?.ToString() ?? key;
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (ListBoxItem category in Categories.Items)
        {
            foreach (var entry in Index.Where(e => e.Page == (EnumMainWindowPage)category.Tag))
            {
                var title = Localize(entry.TitleKey);
                var label = category.Content?.ToString() ?? "";
                var terms = $"{label} {title} {string.Join(" ", entry.RelatedKeys.Select(Localize))}";
                if (!words.All(word => terms.Contains(word, StringComparison.CurrentCultureIgnoreCase))) continue;
                var protocol = entry.Page == SettingsRunners
                    ? RunnerProtocols.FirstOrDefault(p => words.Contains(p, StringComparer.OrdinalIgnoreCase))
                    : null;
                if (protocol != null) title = $"{protocol} · {title}";
                yield return new Match(entry, label, title, category.Uid, protocol);
            }
        }
    }

    private void SearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsInitialized) return;
        var query = Search.Text.Trim();
        var searching = query.Length != 0;
        ClearButton.Visibility = Search.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        SettingsContent.Visibility = searching ? Visibility.Hidden : Visibility.Visible;
        SearchPane.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
        Matches.ItemsSource = searching ? FindMatches(query).ToArray() : null;
        EmptyHint.Visibility = Matches.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (Matches.Items.Count > 0)
        {
            Matches.SelectedIndex = 0;
            Matches.ScrollIntoView(Matches.SelectedItem);
        }
    }

    private void ClearSearch(object sender, RoutedEventArgs e)
    {
        Search.Clear();
        Search.Focus();
    }

    private void CategoryChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsInitialized && e.Source == sender && Search.Text.Length > 0) Search.Clear();
    }

    private void ClearCategorySearch(object sender, MouseButtonEventArgs e)
    {
        // Clicking the current category again doesn't raise SelectionChanged.
        if (Search.Text.Length > 0 && e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(Categories, source) is ListBoxItem)
            Search.Clear();
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Search.Focus();
            Search.SelectAll();
        }
        else if (SearchPane.Visibility == Visibility.Visible && e.Key == Key.Escape)
            ClearSearch(sender, e);
        else if (Search.IsKeyboardFocused && Matches.Items.Count > 0 && e.Key is Key.Down or Key.Up)
        {
            Matches.SelectedIndex = Math.Clamp(Matches.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, Matches.Items.Count - 1);
            Matches.ScrollIntoView(Matches.SelectedItem);
        }
        else if ((Search.IsKeyboardFocused || Keyboard.FocusedElement is ListBoxItem && Matches.IsKeyboardFocusWithin)
                 && e.Key == Key.Enter && Matches.SelectedItem is Match match)
            Navigate(match);
        else
            return;
        e.Handled = true;
    }

    private void OpenMatch(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is Match match) Navigate(match);
    }

    private void Navigate(Match match)
    {
        var entry = match.Entry;
        Search.Clear();
        PageSelector.SetCurrentValue(Selector.SelectedValueProperty, entry.Page);
        // Let Stylet attach the page and WPF measure it before scrolling to a card.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (!IsVisible || !Equals(PageSelector.SelectedValue, entry.Page)
                || SettingsContent.Content is not FrameworkElement page) return;
            var target = entry.Anchor.Length == 0 ? page : page.FindName(entry.Anchor) as FrameworkElement;
            if (target is not { IsVisible: true })
                target = page.FindName("LauncherEnable") as FrameworkElement ?? page;
            if (match.Protocol != null && target is ListBox tabs && tabs.Items.Contains(match.Protocol))
            {
                tabs.SetCurrentValue(Selector.SelectedItemProperty, match.Protocol);
                (tabs.ItemContainerGenerator.ContainerFromItem(match.Protocol) as ListBoxItem)?.Focus();
            }
            else target.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            // Focus only reveals the input. Scroll the full card and its description into view.
            if (page is UserControl { Content: ScrollViewer scroll } && target != page)
            {
                var top = target.TranslatePoint(new Point(), scroll).Y + scroll.VerticalOffset;
                scroll.ScrollToVerticalOffset(Math.Max(0, top - 8));
            }
            else target.BringIntoView();
        }));
    }

    private void OnSettingsUnloaded(object sender, RoutedEventArgs e) => Search.Clear();
}
