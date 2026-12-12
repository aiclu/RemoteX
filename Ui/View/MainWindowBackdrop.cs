using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;

namespace _1RM.View;

internal sealed partial class MainWindowBackdrop
{
    private const int UseImmersiveDarkMode = 20;
    private const int SystemBackdropType = 38;
    private const int NoBackdrop = 1;
    private const int MainWindowMaterial = 2;
    private WindowChrome? _originalChrome;
    private bool _active;
    private bool _dark;

    internal bool Apply(Window window, bool dark)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621) ||
            HwndSource.FromHwnd(handle) is not { CompositionTarget: { } target } source)
            return false;

        if (SystemParameters.HighContrast || window.AllowsTransparency)
        {
            if (_active)
            {
                SetAttribute(source.Handle, SystemBackdropType, NoBackdrop);
                window.SetCurrentValue(WindowChrome.WindowChromeProperty, _originalChrome);
                _originalChrome = null;
                _active = false;
            }
            return false;
        }

        if (_active && _dark == dark) return true;
        SetAttribute(source.Handle, UseImmersiveDarkMode, dark ? 1 : 0);
        if (!_active)
        {
            var chrome = WindowChrome.GetWindowChrome(window);
            if (chrome == null || SetAttribute(source.Handle, SystemBackdropType, MainWindowMaterial) < 0)
                return false;

            // Keep the existing caption and resize hit tests while exposing DWM across the client area.
            _originalChrome = chrome;
            var extended = (WindowChrome)chrome.CloneCurrentValue();
            extended.GlassFrameThickness = WindowChrome.GlassFrameCompleteThickness;
            window.SetCurrentValue(WindowChrome.WindowChromeProperty, extended);
            target.BackgroundColor = System.Windows.Media.Colors.Transparent;
            _active = true;
        }
        _dark = dark;
        return true;
    }

    private static int SetAttribute(IntPtr window, int attribute, int value) =>
        DwmSetWindowAttribute(window, attribute, in value, sizeof(int));

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr window, int attribute, in int value, int size);
}
