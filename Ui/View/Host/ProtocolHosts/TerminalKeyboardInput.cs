#if RUST_SSH
using System;
using System.Windows.Input;
using Microsoft.Terminal.Wpf;

namespace _1RM.View.Host.ProtocolHosts;

internal static class TerminalKeyboardInput
{
    internal static void Attach(TerminalControl terminal, Func<ITerminalConnection?> getConnection)
    {
        // The native terminal does not implement HwndHost.TranslateAcceleratorCore.
        // WPF therefore consumes Tab for focus navigation before the renderer can
        // produce input. Handle only Tab/BackTab on the terminal's own input route;
        // marking KeyDown handled also suppresses its subsequent WM_CHAR message.
        terminal.PreviewKeyDown += (_, e) =>
        {
            if (e.Handled || e.Key != Key.Tab)
                return;

            var input = Keyboard.Modifiers switch
            {
                ModifierKeys.None => "\t",
                ModifierKeys.Shift => "\x1b[Z",
                _ => null,
            };
            if (input == null || getConnection() is not { } connection)
                return;

            e.Handled = true;
            connection.WriteInput(input);
        };
    }
}
#endif
