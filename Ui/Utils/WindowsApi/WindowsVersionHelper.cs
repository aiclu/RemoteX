using System;
using System.Runtime.InteropServices;

namespace _1RM.Utils.WindowsApi
{
    public static class WindowsVersionHelper
    {
        public static bool IsLowerThanWindows10()
        {
            return Environment.OSVersion.Version.Major < 10;
        }
    }

    public static class Win32Api
    {
        [DllImport("user32.dll")]
        public static extern IntPtr FindWindowEx(IntPtr hWndParent, IntPtr hWndChildAfter, string? lpszClass, string lpszTitle);
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int WM_GETOBJECT = 0x003D;
    }
}
