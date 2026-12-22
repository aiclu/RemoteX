#if RUST_SSH
using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Terminal.Wpf;
using Shawn.Utils;
using Shawn.Utils.Wpf;

namespace _1RM.View.Host.ProtocolHosts;

internal static class TerminalKeyboardInput
{
    internal static void Attach(TerminalControl terminal, Func<ITerminalConnection?> getConnection,
        Func<bool> copyOnSelect, Func<string>? readClipboard = null, Action<string>? writeClipboard = null)
    {
        readClipboard ??= Clipboard.GetText;
        writeClipboard ??= Clipboard.SetText;

        void CopySelection()
        {
            try
            {
                // GetSelectedText clears the native selection, so the next right click pastes.
                var text = terminal.GetSelectedText();
                if (!string.IsNullOrEmpty(text))
                    writeClipboard(text);
            }
            catch (Exception ex)
            {
                SimpleLogHelper.Warning($"Terminal copy failed ({ex.GetType().Name})");
            }
        }

        // Selection happens in the child HWND. Leave mouse handling to the renderer
        // and read the selection only after it has processed the button release.
        IntPtr OnMouseMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WmLeftButtonUp = 0x0202;
            if (message == WmLeftButtonUp && copyOnSelect() && getConnection() is { } current)
            {
                terminal.Dispatcher.InvokeAsync(() =>
                {
                    if (terminal.IsLoaded && ReferenceEquals(current, getConnection()) && copyOnSelect())
                        CopySelection();
                }, DispatcherPriority.Input);
            }
            return IntPtr.Zero;
        }

        TerminalContainer? container = null;
        terminal.Loaded += (_, _) =>
        {
            if (container != null) return;
            container = MyVisualTreeHelper.FindVisualChild<TerminalContainer>(terminal);
            if (container != null) container.MessageHook += OnMouseMessage;
        };
        terminal.Unloaded += (_, _) =>
        {
            if (container != null) container.MessageHook -= OnMouseMessage;
            container = null;
        };

        // The native terminal does not implement HwndHost.TranslateAcceleratorCore.
        // Handle shortcuts on the terminal route before WPF navigates or emits WM_CHAR.
        terminal.PreviewKeyDown += (_, e) =>
        {
            if (e.Handled || e.Key is not (Key.Tab or Key.C or Key.V) || getConnection() is not { } connection)
                return;

            if (e.Key != Key.Tab)
            {
                if (Keyboard.Modifiers != (ModifierKeys.Control | ModifierKeys.Shift)) return;
                e.Handled = true;
                if (e.IsRepeat) return;
                if (e.Key == Key.C)
                {
                    CopySelection();
                    return;
                }

                try
                {
                    var text = readClipboard();
                    if (!string.IsNullOrEmpty(text) && ReferenceEquals(connection, getConnection()))
                        connection.WriteInput(text);
                }
                catch (Exception ex)
                {
                    SimpleLogHelper.Warning($"Terminal paste failed ({ex.GetType().Name})");
                }
                return;
            }

            var input = Keyboard.Modifiers switch
            {
                ModifierKeys.None => "\t",
                ModifierKeys.Shift => "\x1b[Z",
                _ => null,
            };
            if (input == null)
                return;

            e.Handled = true;
            connection.WriteInput(input);
        };
    }
}
#endif
