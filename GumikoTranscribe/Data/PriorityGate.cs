namespace GumikoTranscribe.Data;

/// <summary>
/// Lets one caller in at a time, like a semaphore of one. When it is released, callers waiting in the foreground
/// go before those waiting in the background; within each, first come first served.
/// </summary>
internal sealed class PriorityGate
{
    private readonly object _lock = new();
    private readonly LinkedList<TaskCompletionSource> _foreground = new();
    private readonly LinkedList<TaskCompletionSource> _background = new();
    private bool _taken;

    /// <summary>Waits in the foreground.</summary>
    public Task WaitAsync(CancellationToken cancellationToken = default) => WaitAsync(background: false, cancellationToken);

    /// <summary>Completes once the caller holds the gate. Call <see cref="Release"/> when done.</summary>
    public Task WaitAsync(bool background, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            if (!_taken)
            {
                _taken = true;
                return Task.CompletedTask;
            }

            var waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var node = (background ? _background : _foreground).AddLast(waiter);

            if (cancellationToken.CanBeCanceled)
            {
                var registration = cancellationToken.Register(() => Abandon(node, cancellationToken));
                waiter.Task.ContinueWith(_ => registration.Dispose(), TaskScheduler.Default);
            }

            return waiter.Task;
        }
    }

    /// <summary>Hands the gate to the next waiter, foreground first, or opens it.</summary>
    public void Release()
    {
        lock (_lock)
        {
            var next = _foreground.First ?? _background.First;

            if (next is null)
            {
                _taken = false;
                return;
            }

            next.List!.Remove(next);
            next.Value.SetResult();
        }
    }

    private void Abandon(LinkedListNode<TaskCompletionSource> node, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            // Already handed the gate when it is no longer queued.
            if (node.List is null)
            {
                return;
            }

            node.List.Remove(node);
        }

        node.Value.TrySetCanceled(cancellationToken);
    }
}
