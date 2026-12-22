using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using _1RM.View.Utils;

namespace _1RM.Service.RustSsh;

internal static class SshChallenge
{
    // LibraryImport keeps this connection-specific delegate alive until connect returns.
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate int Callback(IntPtr prompt, nuint length, IntPtr response, nuint capacity);

    internal static Callback Create(string protocol, string host, ushort port, string user) =>
        Bind(prompt =>
        {
            var app = Application.Current;
            if (app == null || app.Dispatcher.HasShutdownStarted) return null;
            return app.Dispatcher.Invoke(() =>
            {
                if (app.Dispatcher.HasShutdownStarted) return null;
                var owner = app.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);
                var dialog = new SshChallengeView(new SshChallengeViewModel(
                    $"{protocol}  ·  {user}@{host}:{port}", prompt));
                if (owner != null)
                {
                    dialog.Owner = owner;
                    dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                }
                try { return dialog.ShowDialog() == true ? dialog.Answer.Password : null; }
                finally { dialog.Answer.Clear(); }
            });
        });

    internal static Callback Bind(Func<string, string?> ask) => (prompt, length, response, capacity) =>
    {
        try
        {
            if (prompt == IntPtr.Zero || response == IntPtr.Zero || length > 4096 || capacity > 4096) return -1;
            var text = Marshal.PtrToStringUTF8(prompt, (int)length);
            if (text == null) return -1;
            var answer = ask(text.Trim());
            if (answer == null || Encoding.UTF8.GetByteCount(answer) > (int)capacity) return -1;
            unsafe { return Encoding.UTF8.GetBytes(answer, new Span<byte>(response.ToPointer(), (int)capacity)); }
        }
        catch (Exception)
        {
            // Never unwind through native code or log server prompts and credentials.
            return -1;
        }
    };
}
