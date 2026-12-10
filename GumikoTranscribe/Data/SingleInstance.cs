using System.Runtime.InteropServices;

namespace GumikoTranscribe.Data;

/// <summary>
/// Keeps one copy of the app running per Windows sign-in. Two copies would each hear the hotkey and paste the
/// text twice. A second copy wakes the first, so it can show its window, and then exits.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    public const string DefaultName = "GumikoTranscribe-SingleInstance";

    private const int AsfwAny = -1;

    /// <summary>How long to wait for a copy that is closing, such as one just ended, before waking it instead.</summary>
    private static readonly TimeSpan _closingWait = TimeSpan.FromMilliseconds(500);

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _wake;
    private RegisteredWaitHandle? _waiting;
    private bool _disposed;

    private SingleInstance(Mutex mutex, EventWaitHandle wake)
    {
        _mutex = mutex;
        _wake = wake;
    }

    /// <summary>
    /// Returns the claim when this is the first copy. Otherwise wakes the copy already running and returns null.
    /// </summary>
    public static SingleInstance? Claim(string name = DefaultName)
    {
        var wake = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-Wake");
        var mutex = new Mutex(true, name, out var first);

        if (first || TakeOver(mutex))
        {
            return new SingleInstance(mutex, wake);
        }

        // Windows only lets the copy that has the user's input bring a window to the front. This hands that on.
        AllowSetForegroundWindow(AsfwAny);
        wake.Set();
        wake.Dispose();
        mutex.Dispose();

        return null;
    }

    /// <summary>True when the copy holding the claim lets go of it within <see cref="_closingWait"/>.</summary>
    private static bool TakeOver(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne(_closingWait);
        }
        catch (AbandonedMutexException)
        {
            // The other copy ended without letting go, such as when it was killed. The claim is ours now.
            return true;
        }
    }

    /// <summary>Calls <paramref name="woken"/> on a thread-pool thread each time another copy is started.</summary>
    public void OnWake(Action woken)
    {
        _waiting?.Unregister(null);
        _waiting = ThreadPool.RegisterWaitForSingleObject(_wake, (_, _) => woken(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Lets go of the claim, so a new copy can start. Safe to call more than once.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _waiting?.Unregister(null);
        _wake.Dispose();

        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Not owned by this thread. Closing the handle below lets it go anyway.
        }

        _mutex.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
