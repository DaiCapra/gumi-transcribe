namespace GumikoTranscribe.Presentation;

/// <summary>
/// Runs an async job one at a time. Calls made while it runs are folded into a single run after it, so a burst
/// of changes costs at most one more run. Call it from one thread, such as the UI thread.
/// </summary>
public sealed class Coalescer(Func<Task> run)
{
    private bool _running;
    private bool _again;

    public async Task RunAsync()
    {
        if (_running)
        {
            _again = true;
            return;
        }

        _running = true;

        try
        {
            do
            {
                _again = false;
                await run();
            }
            while (_again);
        }
        finally
        {
            _running = false;
        }
    }
}
