#if RUST_SSH
using System;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using _1RM.Model.Protocol;
using _1RM.Model.Protocol.Base;
using _1RM.Service;
using _1RM.Service.RustSsh;
using Microsoft.Terminal.Wpf;
using Shawn.Utils;
using Stylet;

namespace _1RM.View.Host.ProtocolHosts
{
    /// <summary>
    /// Host for the Rust-backed terminal (SSH / Telnet / Serial). Renders remote
    /// output via <c>Microsoft.Terminal.Wpf.TerminalControl</c>, driven by the
    /// in-process Rust core through <see cref="SshRustBridge"/>.
    ///
    /// Compiled when <c>RUST_SSH</c> is defined.
    /// </summary>
    public sealed partial class RustTerminalHost : HostBase
    {
        private readonly ProtocolBase _protocol;
        private readonly Func<TerminalControl> _terminalFactory;
        private SshRustBridge? _bridge;
        private RustSshConnection? _connection;
        private TerminalControl? _terminal;
        private volatile bool _connectRequested;
        private int _connectionAttempt;
        private bool _invokeOnClosedWhenDisconnected = true;

        public static RustTerminalHost Create(ProtocolBase protocolServer)
        {
            RustTerminalHost? view = null;
            Execute.OnUIThreadSync(() =>
            {
                view = new RustTerminalHost(protocolServer);
            });
            return view!;
        }

        internal RustTerminalHost(ProtocolBase protocolServer, Func<TerminalControl>? terminalFactory = null) : base(protocolServer, true)
        {
            InitializeComponent();
            GridMessageBox.Visibility = Visibility.Collapsed;
            GridLoading.Visibility = Visibility.Visible;
            _protocol = protocolServer;
            _terminalFactory = terminalFactory ?? (() => new TerminalControl { AutoResize = true });
        }

        #region Base Interface

        public override void Conn()
        {
            if (_connectRequested) return;
            _connectRequested = true;
            var attempt = ++_connectionAttempt;

            Status = ProtocolHostStatus.Connecting;
            GridLoading.Visibility = Visibility.Visible;
            GridMessageBox.Visibility = Visibility.Collapsed;

            // Copy needed values so the background task does not touch the UI-owned object.
            var protocol = _protocol;
            var encoding = GetEncoding(protocol);
            var startupCommand = GetStartupAutoCommand(protocol);
            var connectParams = BuildConnectParams(protocol);

            Task.Run(() =>
            {
                var bridge = new SshRustBridge();
                string? error = null;
                Exception? failure = null;
                try
                {
                    error = connectParams.Connect(bridge);
                }
                catch (Exception e)
                {
                    failure = e;
                    error = e.Message;
                }

                Execute.OnUIThread(() => CompleteConnectionAttempt(attempt, bridge, encoding, startupCommand, error, failure));
            });
        }

        public override void ReConn()
        {
            _connectRequested = false;
            GridLoading.Visibility = Visibility.Visible;
            GridMessageBox.Visibility = Visibility.Collapsed;
            _invokeOnClosedWhenDisconnected = false;
            CloseConnection();
            Conn();
            _invokeOnClosedWhenDisconnected = true;
        }

        public override void Close()
        {
            Status = ProtocolHostStatus.Disconnected;
            CloseConnection();
            base.Close();
        }

        public override ProtocolHostType GetProtocolHostType()
        {
            return ProtocolHostType.Native;
        }

        public override IntPtr GetHostHwnd()
        {
            return IntPtr.Zero;
        }

        #endregion Base Interface

        #region helpers

        private void EnsureTerminal()
        {
            if (_terminal != null) return;
            var settings = IoC.Get<ConfigurationService>();
            _terminal = _terminalFactory();
            TerminalKeyboardInput.Attach(_terminal,
                () => Status == ProtocolHostStatus.Connected ? _connection : null,
                () => settings.General.TerminalCopyOnSelect);
            TerminalHost.Children.Add(_terminal);
        }

        internal void CompleteConnectionAttempt(int attempt, SshRustBridge bridge, Encoding encoding,
            string? startupCommand, string? error = null, Exception? failure = null)
        {
            Dispatcher.VerifyAccess();
            // Closing/reconnecting while the worker is connecting invalidates its result.
            if (!_connectRequested || attempt != _connectionAttempt)
            {
                TerminalInitialization.Cleanup(bridge.Dispose);
                return;
            }
            if (error != null)
            {
                TerminalInitialization.Cleanup(bridge.Dispose);
                _connectRequested = false;
                if (failure != null && TerminalInitialization.MessageKey(failure) != TerminalInitialization.Failed)
                {
                    TerminalInitialization.LogFailure("connect dependency", failure);
                    ShowError(IoC.Translate(TerminalInitialization.MessageKey(failure)));
                }
                else
                {
                    ShowError(error);
                }
                return;
            }

            TryAttachConnection(bridge, encoding, startupCommand);
        }

        internal bool TryAttachConnection(SshRustBridge bridge, Encoding encoding, string? startupCommand)
        {
            Dispatcher.VerifyAccess();
            return TerminalInitialization.TryRun(() =>
            {
                _bridge = bridge;
                _connection = new RustSshConnection(bridge, encoding);
                EnsureTerminal();

                // Ignore queued events from a closed, failed or superseded connection.
                bridge.OnData += data => Execute.OnUIThread(() =>
                {
                    if (ReferenceEquals(_bridge, bridge)) _connection?.PushRemoteData(data);
                });
                bridge.OnClosed += () => Execute.OnUIThread(() =>
                {
                    if (ReferenceEquals(_bridge, bridge)) OnDisconnected();
                });
                bridge.OnError += message => Execute.OnUIThread(() =>
                {
                    if (ReferenceEquals(_bridge, bridge)) ShowError(message);
                });

                _terminal!.Connection = _connection;
                if (!string.IsNullOrEmpty(startupCommand))
                    bridge.Write(encoding.GetBytes(startupCommand));

                GridLoading.Visibility = Visibility.Collapsed;
                Status = ProtocolHostStatus.Connected;
            }, () => CloseConnection(discardTerminal: true),
                error => ShowError(IoC.Translate(TerminalInitialization.MessageKey(error))));
        }

        private void CloseConnection(bool discardTerminal = false)
        {
            ++_connectionAttempt;
            _connectRequested = false;
            var connection = _connection;
            var bridge = _bridge;
            _bridge = null;
            _connection = null;
            // Clean up independently: a broken renderer must not prevent the network session
            // from being released, or turn a handled initialization error into a global crash.
            TerminalInitialization.Cleanup(() => connection?.Close());
            TerminalInitialization.Cleanup(() => bridge?.Dispose());
            TerminalInitialization.Cleanup(() => { if (_terminal != null) _terminal.Connection = null!; });
            if (discardTerminal)
            {
                _terminal = null;
                TerminalInitialization.Cleanup(() => TerminalHost.Children.Clear());
            }
        }

        private void OnDisconnected()
        {
            if (_connectRequested == false) return;
            Status = ProtocolHostStatus.Disconnected;
            GridLoading.Visibility = Visibility.Collapsed;
            GridMessageBox.Visibility = Visibility.Visible;
            TbMessageTitle.Visibility = Visibility.Collapsed;
            BtnReconn.Visibility = Visibility.Visible;
            TbMessage.Text = IoC.Translate("Disconnected");
            // If the session never connected successfully, keep the tab open
            // showing the error so the user can see why it failed. Only
            // auto-close when a session that had connected before is torn down.
            if (HasConnected && _invokeOnClosedWhenDisconnected)
                base.OnClosed?.Invoke(base.ConnectionId);
        }

        private void ShowError(string message)
        {
            Status = ProtocolHostStatus.Disconnected;
            GridLoading.Visibility = Visibility.Collapsed;
            GridMessageBox.Visibility = Visibility.Visible;
            TbMessageTitle.Visibility = Visibility.Collapsed;
            BtnReconn.Visibility = Visibility.Visible;
            TbMessage.Text = message;
        }

        /// <summary>
        /// Session byte-stream encoding: SSH/Telnet use UTF-8; Serial uses the
        /// user-configured code page.
        /// </summary>
        private static Encoding GetEncoding(ProtocolBase protocol)
        {
            if (protocol is Serial serial)
            {
                try
                {
                    return Encoding.GetEncoding(serial.EncodingCodePage);
                }
                catch
                {
                    // fall back to UTF-8 for an invalid/unsupported code page
                }
            }
            return Encoding.UTF8;
        }

        private static string? GetStartupAutoCommand(ProtocolBase protocol)
        {
            return protocol switch
            {
                SSH ssh => ssh.StartupAutoCommand,
                Telnet telnet => telnet.StartupAutoCommand,
                Serial serial => serial.StartupAutoCommand,
                _ => null,
            };
        }

        /// <summary>
        /// Capture the protocol-specific connect parameters on the UI thread,
        /// then run the actual FFI connect on the background thread.
        /// </summary>
        private static ConnectParams BuildConnectParams(ProtocolBase protocol)
        {
            switch (protocol)
            {
                case SSH ssh:
                    ssh.DecryptToConnectLevel();
                    // Use the selected authentication method explicitly. Older or
                    // imported records can still contain both fields, and the Rust
                    // core otherwise prefers the password whenever both are set.
                    var usePrivateKey = ssh.UsePrivateKeyForConnect
                                        ?? (!string.IsNullOrEmpty(ssh.PrivateKey)
                                            && string.IsNullOrEmpty(ssh.Password));
                    return new SshConnectParams(
                        ssh.Address,
                        (ushort)ssh.GetPort(),
                        ssh.UserName,
                        usePrivateKey ? null : (string.IsNullOrEmpty(ssh.Password) ? null : ssh.Password),
                        usePrivateKey ? (string.IsNullOrEmpty(ssh.PrivateKey) ? null : ssh.PrivateKey) : null);
                case Telnet telnet:
                    return new TelnetConnectParams(telnet.Address, (ushort)telnet.GetPort());
                case Serial serial:
                    return new SerialConnectParams(serial);
                default:
                    throw new NotSupportedException($"Protocol {protocol.GetType().Name} is not supported by RustTerminalHost");
            }
        }

        private abstract class ConnectParams
        {
            public abstract string? Connect(SshRustBridge bridge);
        }

        private sealed class SshConnectParams : ConnectParams
        {
            private readonly string _host;
            private readonly ushort _port;
            private readonly string _user;
            private readonly string? _password;
            private readonly string? _keyPath;

            public SshConnectParams(string host, ushort port, string user, string? password, string? keyPath)
            {
                _host = host;
                _port = port;
                _user = user;
                _password = password;
                _keyPath = keyPath;
            }

            public override string? Connect(SshRustBridge bridge) => bridge.Connect(_host, _port, _user, _password, _keyPath);
        }

        private sealed class TelnetConnectParams : ConnectParams
        {
            private readonly string _host;
            private readonly ushort _port;

            public TelnetConnectParams(string host, ushort port)
            {
                _host = host;
                _port = port;
            }

            public override string? Connect(SshRustBridge bridge) => bridge.ConnectTelnet(_host, _port);
        }

        private sealed class SerialConnectParams : ConnectParams
        {
            private readonly string _portName;
            private readonly uint _baudRate;
            private readonly byte _dataBits;
            private readonly byte _parity;
            private readonly byte _stopBits;
            private readonly byte _flowControl;

            public SerialConnectParams(Serial serial)
            {
                _portName = serial.SerialPort;
                _baudRate = (uint)serial.GetBitRate();
                _dataBits = byte.TryParse(serial.DataBits, out var db) ? db : (byte)8;
                _parity = serial.Parity switch
                {
                    "ODD" => (byte)1,
                    "EVEN" => (byte)2,
                    "MARK" => (byte)3,
                    "SPACE" => (byte)4,
                    _ => (byte)0,
                };
                _stopBits = serial.StopBits == "2" ? (byte)1 : (byte)0;
                _flowControl = serial.FlowControl switch
                {
                    "XON/XOFF" => (byte)1,
                    "RTS/CTS" => (byte)2,
                    "DSR/DTR" => (byte)3,
                    _ => (byte)0,
                };
            }

            public override string? Connect(SshRustBridge bridge) => bridge.ConnectSerial(_portName, _baudRate, _dataBits, _parity, _stopBits, _flowControl);
        }

        private void BtnCancel_OnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void BtnReconn_OnClick(object sender, RoutedEventArgs e)
        {
            ReConn();
        }

        #endregion helpers
    }
}
#endif
