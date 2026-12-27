using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Shawn.Utils.Wpf.Controls
{
    public static class WindowExtensions
    {
        #region Window Flashing API Stuff

        private const UInt32 FLASHW_STOP = 0; //Stop flashing. The system restores the window to its original state.
        private const UInt32 FLASHW_TRAY = 2; //Flash the taskbar button.
        private const UInt32 FLASHW_TIMER = 4; //Flash continuously, until the FLASHW_STOP flag is set.

        [StructLayout(LayoutKind.Sequential)]
        private struct FLASHWINFO
        {
            public UInt32 cbSize; //The size of the structure in bytes.
            public IntPtr hwnd; //A Handle to the Window to be Flashed. The window can be either opened or minimized.
            public UInt32 dwFlags; //The Flash Status.
            public UInt32 uCount; // number of times to flash the window
            public UInt32 dwTimeout; //The rate at which the Window is to be flashed, in milliseconds. If Zero, the function uses the default cursor blink rate.
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

        #endregion Window Flashing API Stuff

        public static void Flash(this IntPtr hwnd, UInt32 count = UInt32.MaxValue, UInt32 interval = 500)
        {
            FLASHWINFO info = new FLASHWINFO
            {
                hwnd = hwnd,
                dwFlags = FLASHW_TRAY | FLASHW_TIMER,
                uCount = count,
                dwTimeout = interval
            };

            info.cbSize = Convert.ToUInt32(Marshal.SizeOf(info));
            FlashWindowEx(ref info);
        }

        public static void Flash(this Window win, UInt32 count = UInt32.MaxValue, UInt32 interval = 500)
        {
            WindowInteropHelper h = new WindowInteropHelper(win);
            Flash(h.Handle, count, interval);
        }

        public static void FlashIfNotActive(this Window win, UInt32 count = UInt32.MaxValue, UInt32 interval = 500)
        {
            if (win.IsLoaded)
            {
                //Don't flash if the window is active
                win.Dispatcher.Invoke(() =>
                {
                    if (win.IsActive) return;
                    Flash(win, count, interval);
                });
            }
        }

        public static void StopFlash(IntPtr hwnd)
        {
            FLASHWINFO info = new FLASHWINFO
            {
                hwnd = hwnd,
                dwFlags = FLASHW_STOP,
                uCount = UInt32.MaxValue,
                dwTimeout = 0
            };

            info.cbSize = Convert.ToUInt32(Marshal.SizeOf(info));
            FlashWindowEx(ref info);
        }

        public static void StopFlashingWindow(this Window win)
        {
            WindowInteropHelper h = new WindowInteropHelper(win);
            StopFlash(h.Handle);
        }
    }
}