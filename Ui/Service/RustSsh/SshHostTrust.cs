using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;

namespace _1RM.Service.RustSsh;

/// <summary>SSH and SFTP share one explicit trust decision per host and port.</summary>
internal sealed class SshHostTrust(string directory, Func<string, string, bool> confirm)
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate int Callback(IntPtr fingerprint, nuint length);

    // Serialize only onboarding. A transfer may open several worker connections.
    private static readonly object FirstUse = new();

    internal static SshHostTrust Create() =>
        new(Path.Combine(AppPathHelper.Instance.LocalityDirPath, "ssh-host-keys"), Confirm);

    internal string? Error { get; private set; }

    internal Callback Bind(string host, ushort port) => (pointer, length) =>
    {
        try
        {
            if (pointer != IntPtr.Zero && length == 50 &&
                Marshal.PtrToStringUTF8(pointer, (int)length) is { } fingerprint &&
                Verify(host, port, fingerprint))
                return 1;
            Error ??= IoC.Translate("SshKeyCancelled");
        }
        catch (Exception)
        {
            // Storage failures and UI shutdown must not escape the native callback.
            Error = "Cannot verify SSH host key.";
            try { Error = IoC.Translate("SshKeyStoreError"); } catch { }
        }
        return 0;
    };

    internal bool Verify(string host, ushort port, string fingerprint)
    {
        if (string.IsNullOrWhiteSpace(host) || host.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)
                || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) ||
            port == 0 || !fingerprint.StartsWith("SHA256:", StringComparison.Ordinal) ||
            fingerprint.Length != 50 || fingerprint.AsSpan(7).ContainsAnyExcept(
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/"))
            return false;

        var name = IPAddress.TryParse(host, out var address) ? address.ToString() : host.ToLowerInvariant();
        var endpoint = $"[{name}]:{port}";
        var file = Path.Combine(directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint))) + ".txt");
        bool Matches()
        {
            var lines = File.ReadAllLines(file);
            if (lines.Length != 2 || lines[0] != endpoint)
                throw new InvalidDataException();
            if (lines[1] == fingerprint) return true;
            Error = IoC.Translate("SshKeyChanged", endpoint, lines[1], fingerprint, file);
            return false;
        }

        if (File.Exists(file)) return Matches();
        lock (FirstUse)
        {
            if (File.Exists(file)) return Matches();
            if (!confirm(endpoint, fingerprint)) return false;
            Directory.CreateDirectory(directory);
            var temp = Path.Combine(directory, Path.GetRandomFileName());
            try
            {
                File.WriteAllLines(temp, [endpoint, fingerprint]);
                try { File.Move(temp, file); }
                catch (IOException) when (File.Exists(file)) { return Matches(); }
                return true;
            }
            finally { File.Delete(temp); }
        }
    }

    private static bool Confirm(string endpoint, string fingerprint)
    {
        var app = Application.Current;
        if (app == null) return false;
        var dispatcher = app.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted) return false;
        return dispatcher.Invoke(() =>
        {
            if (dispatcher.HasShutdownStarted) return false;
            var owner = app.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);
            var message = IoC.Translate("SshKeyFirst", endpoint, fingerprint);
            var title = IoC.Translate("SshKeyTitle");
            var result = owner == null
                ? MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
                : MessageBox.Show(owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            return result == MessageBoxResult.Yes;
        });
    }
}
