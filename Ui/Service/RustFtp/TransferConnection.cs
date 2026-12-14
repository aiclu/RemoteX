using System;
using System.Threading;
using System.Threading.Tasks;
using Shawn.Utils;

namespace _1RM.Service.RustFtp;

// Native connection and disconnect can both block. Closing a tab must not wait on either,
// and a session returned after the tab has closed must still be released exactly once.
internal sealed class TransferConnection<T>(Task<T> pending) where T : class, IDisposable
{
    private int _released;

    public bool IsConnected => Volatile.Read(ref _released) == 0 && pending.IsCompletedSuccessfully;

    public async Task<T?> GetAsync()
    {
        if (Volatile.Read(ref _released) != 0) return null;
        var session = await pending.ConfigureAwait(false);
        return Volatile.Read(ref _released) == 0 ? session : null;
    }

    public Task ReleaseAsync()
    {
        if (Interlocked.Exchange(ref _released, 1) != 0) return Task.CompletedTask;
        return Task.Run(async () =>
        {
            try
            {
                var session = await pending.ConfigureAwait(false);
                session.Dispose();
            }
            catch (Exception ex)
            {
                SimpleLogHelper.Warning($"Transfer connection cleanup: {ex.GetType().Name} (0x{ex.HResult:X8})");
            }
        });
    }
}
