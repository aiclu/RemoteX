using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace _1RM.Service
{
    // One system subscription, shared by the currently loaded opt-in surfaces.
    internal sealed class FluentAppearanceService : IDisposable
    {
        private readonly ConfigurationService _configuration;
        private EventHandler? _changed;
        private bool _disposed;
        public FluentAppearanceService(ConfigurationService configuration) => _configuration = configuration;
        public event EventHandler Changed
        {
            add
            {
                if (_disposed) return;
                if (_changed == null)
                {
                    SystemEvents.UserPreferenceChanged += SystemChanged;
                    SystemParameters.StaticPropertyChanged += ParametersChanged;
                }
                _changed += value;
            }
            remove
            {
                _changed -= value;
                if (_changed == null) Unsubscribe();
            }
        }
        private void SystemChanged(object sender, UserPreferenceChangedEventArgs e) => NotifyChanged();
        private void ParametersChanged(object? sender, PropertyChangedEventArgs e) => NotifyChanged();
        public void NotifyChanged()
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (_disposed || dispatcher == null || dispatcher.HasShutdownStarted) return;
            if (!dispatcher.CheckAccess()) { dispatcher.BeginInvoke(new Action(NotifyChanged)); return; }
            if (Application.Current is { } app) ApplyColors(app.Resources, _configuration.Theme.ColorMode);
            _changed?.Invoke(this, EventArgs.Empty);
        }
        internal bool UsesDarkTheme => FluentPreferences.UseDark(_configuration.Theme.ColorMode, SystemUsesLight());
        public void ApplyPalette(ResourceDictionary resources) => ApplyPalette(resources, UsesDarkTheme, SystemParameters.HighContrast);

        internal static void ApplyPalette(ResourceDictionary resources, bool dark, bool highContrast)
        {
            Brush ColorBrush(string value) { var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)); brush.Freeze(); return brush; }
            resources["FluentCanvas"] = highContrast ? SystemColors.WindowBrush : ColorBrush(dark ? "#202020" : "#F3F3F3");
            resources["FluentSurface"] = highContrast ? SystemColors.WindowBrush : ColorBrush(dark ? "#292929" : "#FFFFFF");
            resources["FluentCard"] = highContrast ? SystemColors.WindowBrush : ColorBrush(dark ? "#2B2B2B" : "#FAFAFA");
            resources["FluentCardStroke"] = highContrast ? SystemColors.WindowTextBrush : ColorBrush(dark ? "#404040" : "#E5E5E5");
            resources["FluentNavigationAccent"] = highContrast ? SystemColors.HighlightTextBrush : ColorBrush(dark ? "#B4CCE7" : "#53647B");
            resources["FluentText"] = highContrast ? SystemColors.WindowTextBrush : ColorBrush(dark ? "#F5F5F5" : "#1B1B1B");
            resources["FluentMuted"] = highContrast ? SystemColors.WindowTextBrush : ColorBrush(dark ? "#C0C0C0" : "#606060");
            resources["FluentError"] = highContrast ? SystemColors.WindowTextBrush : ColorBrush(dark ? "#FF99A4" : "#C42B1C");
            resources["FluentStroke"] = highContrast ? SystemColors.WindowTextBrush : ColorBrush(dark ? "#484848" : "#DDDDDD");
            resources["FluentHover"] = highContrast ? SystemColors.ControlBrush : ColorBrush(dark ? "#383838" : "#E9E9E9");
            resources["FluentAccent"] = highContrast ? SystemColors.HighlightBrush : ColorBrush(dark ? "#60CDFF" : "#005FB8");
            resources["FluentAccentText"] = highContrast ? SystemColors.HighlightTextBrush : ColorBrush(dark ? "#002238" : "#FFFFFF");
            resources["FluentSelection"] = highContrast ? SystemColors.HighlightBrush : ColorBrush(dark ? "#293F49" : "#E7F0F8");
            resources["FluentSelectionText"] = highContrast ? SystemColors.HighlightTextBrush : resources["FluentText"];
            resources["FluentNavigationSurface"] = highContrast ? SystemColors.HighlightBrush : ColorBrush(dark ? "#353535" : "#FDFDFD");
            resources["FluentControlAccent"] = highContrast ? SystemColors.HighlightBrush : resources["FluentNavigationAccent"];
        }
        internal static void ApplyColors(ResourceDictionary resources, string? mode)
        {
            ApplyPalette(resources, FluentPreferences.UseDark(mode, SystemUsesLight()), SystemParameters.HighContrast);
            ApplyAliases(resources);
            resources["PrimaryColor"] = resources["AccentMidColor"];
            resources["DarkPrimaryColor"] = resources["AccentDarkColor"];
        }

        internal static void ApplyAliases(ResourceDictionary resources)
        {
            foreach (var pair in new[] {
                ("BackgroundBrush", "FluentSurface"), ("BackgroundTextBrush", "FluentText"),
                ("PrimaryMidBrush", "FluentSurface"), ("PrimaryLightBrush", "FluentHover"),
                ("PrimaryDarkBrush", "FluentCanvas"), ("PrimaryTextBrush", "FluentText"),
                ("AccentMidBrush", "FluentAccent"), ("AccentLightBrush", "FluentAccent"),
                ("AccentDarkBrush", "FluentAccent"), ("AccentTextBrush", "FluentAccentText"),
                ("DefaultBorderBrush", "FluentStroke") })
            {
                resources[pair.Item1] = resources[pair.Item2];
                if (resources[pair.Item2] is SolidColorBrush brush)
                    resources[pair.Item1.Replace("Brush", "Color")] = brush.Color;
            }
        }
        private static bool SystemUsesLight()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return !Equals(key?.GetValue("AppsUseLightTheme"), 0);
            }
            catch (System.Security.SecurityException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
            catch (System.IO.IOException) { return true; }
        }
        private void Unsubscribe()
        {
            SystemEvents.UserPreferenceChanged -= SystemChanged;
            SystemParameters.StaticPropertyChanged -= ParametersChanged;
        }
        public void Dispose() { _disposed = true; Unsubscribe(); _changed = null; }
    }
}
