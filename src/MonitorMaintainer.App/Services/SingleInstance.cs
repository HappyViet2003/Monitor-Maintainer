using System.Security.Cryptography;
using System.Text;
using System.Threading;
using MonitorMaintainer.Core.Infrastructure;

namespace MonitorMaintainer.App.Services;

/// <summary>
/// Ensures one tray app per data folder. A second start asks the running app to open its window.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private bool _disposed;

    private SingleInstance(Mutex mutex, EventWaitHandle showEvent)
    {
        _mutex = mutex;
        _showEvent = showEvent;
    }

    /// <summary>Returns <c>null</c> (after signalling the running app) when another instance already runs.</summary>
    public static SingleInstance? TryStart(AppPaths paths, Action showRequested)
    {
        var name = Name(paths);
        var mutex = new Mutex(initiallyOwned: true, $@"Local\{name}", out var createdNew);
        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{name}-show");
        if (!createdNew)
        {
            showEvent.Set();
            showEvent.Dispose();
            mutex.Dispose();
            return null;
        }

        var instance = new SingleInstance(mutex, showEvent);
        var listener = new Thread(() =>
        {
            while (!instance._disposed && showEvent.WaitOne())
            {
                if (!instance._disposed)
                {
                    showRequested();
                }
            }
        })
        { IsBackground = true, Name = "SingleInstance" };
        listener.Start();
        return instance;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _showEvent.Set();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }

    private static string Name(AppPaths paths)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(paths.Root.ToUpperInvariant()));
        return $"Monitor-Maintainer-{Convert.ToHexString(hash, 0, 6)}";
    }
}
