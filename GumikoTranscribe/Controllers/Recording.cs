using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

/// <summary>
/// A clip being recorded: the task that opens the microphone, the timer that ends it, its transcription,
/// and where its text goes.
/// </summary>
internal sealed class Recording(ModelInfo model, string? language, DateTimeOffset startedAt, ITimer timer, PasteTarget target)
{
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long _processingTicks;
    private int _pieces;

    /// <summary>Opens the microphone. Set under the controller's lock, right after construction.</summary>
    public Task Start { get; set; } = Task.CompletedTask;

    /// <summary>Set by <see cref="Start"/> before the microphone opens.</summary>
    public LiveTranscription? Live { get; set; }

    public ModelInfo Model { get; } = model;

    public string? Language { get; } = language;

    /// <summary>Time the model spent on the clip's pieces.</summary>
    public TimeSpan Processing => TimeSpan.FromTicks(Interlocked.Read(ref _processingTicks));

    public int Pieces => Volatile.Read(ref _pieces);

    public DateTimeOffset StartedAt { get; } = startedAt;

    public ITimer Timer { get; } = timer;

    /// <summary>The window in front when the hotkey went down, where the text is pasted.</summary>
    public PasteTarget Target { get; } = target;

    /// <summary>The app and the text before the caret when the hotkey went down, read in the background.</summary>
    public Task<TextContext?> Context { get; set; } = Task.FromResult<TextContext?>(null);

    /// <summary>Set by Cancel. A model that is already running still finishes; its text is dropped.</summary>
    public CancellationToken Cancelled => _cancellation.Token;

    /// <summary>Completes once the microphone is closed after a release, however that went.</summary>
    public Task Stopped => _stopped.Task;

    public void AddPiece(TimeSpan processing)
    {
        Interlocked.Add(ref _processingTicks, processing.Ticks);
        Interlocked.Increment(ref _pieces);
    }

    public void Cancel() => _cancellation.Cancel();

    public void MarkStopped() => _stopped.TrySetResult();
}
