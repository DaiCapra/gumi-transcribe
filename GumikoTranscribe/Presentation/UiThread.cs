namespace GumikoTranscribe.Presentation;

/// <summary>
/// The thread an object was made on: the UI thread, for view models made there. Controllers raise events on
/// any thread, so view models move their handling here before touching bound properties.
/// </summary>
public sealed class UiThread
{
    // Null in tests, where everything runs at once.
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;

    /// <summary>True when on that thread, or when there is none to move to.</summary>
    public bool IsCurrent => _context is null || _context == SynchronizationContext.Current;

    /// <summary>Runs the action at once when <see cref="IsCurrent"/>, otherwise posts it to that thread.</summary>
    public void Run(Action action)
    {
        if (IsCurrent)
        {
            action();
        }
        else
        {
            Post(action);
        }
    }

    /// <summary>Queues the action on that thread, or runs it at once when there is none.</summary>
    public void Post(Action action)
    {
        if (_context is null)
        {
            action();
        }
        else
        {
            _context.Post(_ => action(), null);
        }
    }
}
