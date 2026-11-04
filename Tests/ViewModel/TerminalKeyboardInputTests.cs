using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using _1RM.View.Host.ProtocolHosts;
using Microsoft.Terminal.Wpf;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shawn.Utils.Wpf;

namespace Tests.ViewModel;

[TestClass, DoNotParallelize]
public class TerminalKeyboardInputTests
{
    private sealed class RecordingConnection : ITerminalConnection
    {
        public readonly List<string> Input = new();
        public event EventHandler<TerminalOutputEventArgs>? TerminalOutput;
        public void WriteInput(string data) => Input.Add(data);
        public void Start() { }
        public void Resize(uint rows, uint columns) { }
        public void Close() { }
        public void Output(string text) => TerminalOutput?.Invoke(this, new TerminalOutputEventArgs(text));
    }

    // Use the real renderer and the WPF/Win32 message pump, but an in-memory
    // connection and an off-screen window. No global input or SSH server is used.
    private sealed class TerminalWindow : IDisposable
    {
        public readonly TerminalControl Terminal = new() { AutoResize = true };
        public readonly RecordingConnection Connection = new();
        public ITerminalConnection? ActiveConnection;
        public readonly Button Next = new() { Content = "Outside terminal" };
        private readonly HwndSource _source;
        public readonly TerminalContainer Container;

        public TerminalWindow()
        {
            ActiveConnection = Connection;
            TerminalKeyboardInput.Attach(Terminal, () => ActiveConnection);
            var root = new DockPanel();
            DockPanel.SetDock(Next, Dock.Bottom);
            root.Children.Add(Next);
            root.Children.Add(Terminal);
            _source = new HwndSource(new HwndSourceParameters("RemoteX terminal keyboard test")
            {
                PositionX = -32000, PositionY = -32000, Width = 480, Height = 280,
                WindowStyle = unchecked((int)0x90000000), // WS_POPUP | WS_VISIBLE
                ExtendedWindowStyle = 0x08000080, // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            }) { RootVisual = root };
            Pump();
            Container = MyVisualTreeHelper.FindVisualChild<TerminalContainer>(Terminal)!;
            Assert.IsNotNull(Container);
            Assert.AreNotEqual(IntPtr.Zero, Container.Handle);
            Terminal.Connection = Connection;
            Terminal.Focus();
            Pump();
            Assert.AreEqual(Container.Handle, GetFocus());
        }

        public void SendTab(ModifierKeys modifiers = ModifierKeys.None, bool outsideTerminal = false)
            => SendKey(9, 0x0F, modifiers, outsideTerminal);

        public void FocusOutside()
        {
            // A click in WPF also focuses its top-level HWND. In a NOACTIVATE
            // test window, Button.Focus alone only changes WPF's logical focus.
            Assert.IsTrue(Next.Focus());
            SetFocus(_source.Handle);
            Assert.AreEqual(_source.Handle, GetFocus());
        }

        public void SendKey(int key, int scanCode, ModifierKeys modifiers = ModifierKeys.None, bool outsideTerminal = false)
        {
            using var state = new KeyboardState(modifiers);
            var target = outsideTerminal ? _source.Handle : Container.Handle;
            var flags = 1 | (scanCode << 16);
            Assert.IsTrue(PostMessage(target, 0x100, (IntPtr)key, (IntPtr)flags));
            Assert.IsTrue(PostMessage(target, 0x101, (IntPtr)key, new IntPtr(flags | unchecked((int)0xC0000000))));
            Pump();
        }

        public void Dispose()
        {
            Terminal.Connection = null!;
            _source.Dispose();
            Pump();
        }
    }

    // SetKeyboardState changes this test thread only; restore it even on failure.
    private sealed class KeyboardState : IDisposable
    {
        private readonly byte[] _previous = new byte[256];
        public KeyboardState(ModifierKeys modifiers)
        {
            Assert.IsTrue(GetKeyboardState(_previous));
            var current = new byte[256];
            if (modifiers.HasFlag(ModifierKeys.Shift)) current[0x10] = current[0xA0] = 0x80;
            if (modifiers.HasFlag(ModifierKeys.Control)) current[0x11] = current[0xA2] = 0x80;
            if (modifiers.HasFlag(ModifierKeys.Alt)) current[0x12] = current[0xA4] = 0x80;
            Assert.IsTrue(SetKeyboardState(current));
        }
        public void Dispose() => SetKeyboardState(_previous);
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    [TestMethod]
    public void TabSendsOneCompletionCharacterAndKeepsNativeFocus() => WpfTestHost.Run(() =>
    {
        using var window = new TerminalWindow();
        window.SendTab();
        CollectionAssert.AreEqual(new[] { "\t" }, window.Connection.Input,
            $"Input count: {window.Connection.Input.Count}; terminal still focused: {GetFocus() == window.Container.Handle}");
        Assert.AreEqual(window.Container.Handle, GetFocus(), "Tab must not leave the native terminal.");
        window.SendTab();
        CollectionAssert.AreEqual(new[] { "\t", "\t" }, window.Connection.Input);
    });

    [TestMethod]
    public void ShiftTabSendsBackTabAndKeepsNativeFocus() => WpfTestHost.Run(() =>
    {
        using var window = new TerminalWindow();
        window.SendTab(ModifierKeys.Shift);
        CollectionAssert.AreEqual(new[] { "\x1b[Z" }, window.Connection.Input);
        Assert.AreEqual(window.Container.Handle, GetFocus());
    });

    [DataTestMethod]
    [DataRow(ModifierKeys.Control)]
    [DataRow(ModifierKeys.Control | ModifierKeys.Shift)]
    [DataRow(ModifierKeys.Alt)]
    public void ModifiedTabShortcutsRemainAvailableToTheApplication(ModifierKeys modifiers) => WpfTestHost.Run(() =>
    {
        using var window = new TerminalWindow();
        var receivedByApplication = false;
        window.Terminal.KeyDown += (_, e) =>
        {
            receivedByApplication = true;
            e.Handled = true; // Simulates an application shortcut, not a shell input.
        };
        window.SendTab(modifiers);
        Assert.IsTrue(receivedByApplication);
        Assert.AreEqual(0, window.Connection.Input.Count);
    });

    [TestMethod]
    public void OrdinaryTypingArrowKeysAndControlCStillUseTheNativeRenderer() => WpfTestHost.Run(() =>
    {
        using var window = new TerminalWindow();
        window.SendKey(0x41, 0x1E); // A
        window.SendKey(0x26, 0x48); // Up
        window.SendKey(0x43, 0x2E, ModifierKeys.Control); // Ctrl+C
        CollectionAssert.AreEqual(new[] { "a", "\x1b[A", "\x03" }, window.Connection.Input);
        Assert.AreEqual(window.Container.Handle, GetFocus());
    });

    [TestMethod]
    public void TabOutsideTheTerminalDoesNotSendRemoteInput() => WpfTestHost.Run(() =>
    {
        using var window = new TerminalWindow();
        window.FocusOutside();
        Assert.IsTrue(window.Next.IsKeyboardFocused, "The outside button must have keyboard focus before sending Tab.");
        window.SendTab(outsideTerminal: true);
        Assert.AreEqual(0, window.Connection.Input.Count, $"WPF focus after Tab: {Keyboard.FocusedElement?.GetType().Name}");
    });

    [TestMethod]
    public void DisconnectStopsSendingAndReconnectUsesOnlyTheCurrentConnection() => WpfTestHost.Run(() =>
    {
        using var window = new TerminalWindow();
        window.ActiveConnection = null;
        window.Terminal.Connection = null!;
        window.SendTab();
        Assert.AreEqual(0, window.Connection.Input.Count);
        var reconnected = new RecordingConnection();
        window.ActiveConnection = reconnected;
        window.Terminal.Connection = reconnected;
        window.Terminal.Focus();
        window.SendTab();
        window.SendTab();
        Assert.AreEqual(0, window.Connection.Input.Count);
        CollectionAssert.AreEqual(new[] { "\t", "\t" }, reconnected.Input);
        Assert.AreEqual(window.Container.Handle, GetFocus());
    });

    [DllImport("user32.dll")]
    private static extern IntPtr GetFocus();

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState([Out] byte[] state);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState(byte[] state);

    [DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
}
