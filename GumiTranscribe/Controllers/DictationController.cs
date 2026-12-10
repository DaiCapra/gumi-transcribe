using System.ComponentModel;
using System.Diagnostics;
using GumiTranscribe.Data;

namespace GumiTranscribe.Controllers;

/// <summary>
/// Idle → Recording → Transcribing → Idle. Transcribed text is handed to listeners (the history saves it
/// when turned on) and never written to the log: the log only gets durations, timings and model names.
/// </summary>
public sealed class DictationController : IDictationController, IDisposable
{
    /// <summary>Clips shorter than this are usually an accidental tap of the hotkey.</summary>
    public static readonly TimeSpan MinDuration = TimeSpan.FromSeconds(0.3);

    /// <summary>A clip stops recording on its own after this.</summary>
    public static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(5);

    /// <summary>
    /// A clip whose loudest moment stays under this is treated as silence. Whisper tends to invent
    /// text such as "Thank you." for silence. A quiet room is around 0.01.
    /// </summary>
    public const float SilenceLevel = 0.003f;

    private readonly IKeyboardHook _hook;
    private readonly IAudioRecorder _recorder;
    private readonly ITranscriber _transcriber;
    private readonly ISpeechDetector _speech;
    private readonly ISettingsStore _settings;
    private readonly IModelCatalog _catalog;
    private readonly IModelStore _store;
    private readonly IModelsController _models;
    private readonly ITextPaster _paster;
    private readonly ModelPreloader _preloader;
    private readonly TimeProvider _time;
    private readonly IAppLog _log;
    private readonly object _lock = new();

    // Separate from _lock: the capture thread takes it for every buffer, and stopping the recorder
    // under _lock waits for the capture thread to finish.
    private readonly object _levelLock = new();

    private DictationState _state = new(DictationStatus.Idle);

    // Set exactly while the state is Recording.
    private Recording? _recording;

    // The clip being stopped and transcribed after a release, so Cancel can drop it.
    private Recording? _transcribing;

    // A cancelled clip's microphone still closing; the next clip opens it once this is done.
    private Task _discarding = Task.CompletedTask;
    private float _peakLevel;

    // The clip the recorder's audio goes to. Set before each recorder start, so late audio from a clip
    // being stopped still reaches its own.
    private volatile LiveTranscription? _capturing;

    public DictationController(
        IKeyboardHook hook,
        IAudioRecorder recorder,
        ITranscriber transcriber,
        ISpeechDetector speech,
        ISettingsStore settings,
        IModelCatalog catalog,
        IModelStore store,
        IModelsController models,
        ITextPaster paster,
        IAppLog log,
        TimeProvider? time = null)
    {
        _hook = hook;
        _recorder = recorder;
        _transcriber = transcriber;
        _speech = speech;
        _settings = settings;
        _catalog = catalog;
        _store = store;
        _models = models;
        _paster = paster;
        _log = log;
        _time = time ?? TimeProvider.System;
        _preloader = new ModelPreloader(transcriber, settings, log);

        _recorder.Level += OnLevel;
        _recorder.Samples += OnSamples;
    }

    public event Action<DictationState>? StateChanged;

    public event Action<float>? LevelChanged;

    public event Action<Transcript>? Transcribed;

    public event Action<PartialText>? PartialTranscribed;

    public event Action? LoadingChanged
    {
        add => _preloader.LoadingChanged += value;
        remove => _preloader.LoadingChanged -= value;
    }

    public string? LoadingModelId => _preloader.LoadingModelId;

    public DictationState State
    {
        get
        {
            lock (_lock)
            {
                return _state;
            }
        }
    }

    public void Start()
    {
        _hook.Pressed += OnHookPressed;
        _hook.Released += OnHookReleased;
        _hook.EscapePressed += Cancel;
        _hook.SetCombo(_settings.Load().HotKey);

        try
        {
            _hook.Install();
        }
        catch (Win32Exception ex)
        {
            _log.Write($"The hotkey is not available: {ex.Message}");
        }

        _models.Changed += (_, _) => _ = PreloadAsync();
        _settings.Changed += settings => _ = PreloadAsync();
        _ = PreloadAsync();
    }

    public async Task PressAsync()
    {
        Recording recording;

        lock (_lock)
        {
            if (_state.Status != DictationStatus.Idle)
            {
                return;
            }

            var model = ActiveModel();

            if (model is null)
            {
                SetState(Idle(Strings.Dictation_NoModel));
                return;
            }

            lock (_levelLock)
            {
                _peakLevel = 0;
            }

            var settings = _settings.Load();
            var discarding = _discarding;

            recording = new Recording(
                model,
                LanguageFor(model, settings.Language),
                _time.GetUtcNow(),
                _time.CreateTimer(_ => _ = ReleaseAsync(), null, MaxDuration, Timeout.InfiniteTimeSpan),
                _paster.CaptureTarget());

            if (settings.Language is not null && recording.Language != settings.Language)
            {
                _log.Write($"{model.Name} doesn't transcribe '{settings.Language}', using {recording.Language ?? "automatic"} instead");
            }

            // Opening the device can take a moment, so it runs off the UI thread. Release waits for it.
            var started = recording;
            recording.Start = Task.Run(async () =>
            {
                await discarding;
                // The detector finds both the silence to skip and the pauses to cut at.
                var detect = settings.SkipSilence || settings.TranscribeWhileSpeaking;
                var showText = settings.TranscribeWhileSpeaking && settings.ShowTextWhileSpeaking;
                var live = new LiveTranscription(
                    detect ? _speech.Open() : null,
                    piece => TranscribeCountedAsync(started, piece),
                    split: settings.TranscribeWhileSpeaking,
                    trim: settings.SkipSilence,
                    started.Cancelled,
                    preview: showText ? (piece, stop) => PreviewPieceAsync(started, piece, stop) : null);

                if (showText)
                {
                    live.TextChanged += text =>
                    {
                        if (!started.Cancelled.IsCancellationRequested)
                        {
                            PartialTranscribed?.Invoke(text);
                        }
                    };
                }
                started.Live = live;
                _capturing = live;
                _recorder.Start(settings.MicrophoneId);
            });
            _recording = recording;
            SetState(new DictationState(DictationStatus.Recording));
        }

        try
        {
            await recording.Start;
            _log.Write("Recording started");
        }
        catch (AudioDeviceException ex)
        {
            _log.Write($"Could not start recording: {ex.Message}");

            lock (_lock)
            {
                // Release may already have handled it.
                if (_recording == recording)
                {
                    EndRecording();
                    SetState(Idle(ex.Message));
                }
            }
        }
    }

    public async Task ReleaseAsync()
    {
        Recording recording;

        lock (_lock)
        {
            if (_state.Status != DictationStatus.Recording)
            {
                return;
            }

            recording = EndRecording();
            _transcribing = recording;

            // Busy from here, so a new press waits until this clip is done.
            SetState(new DictationState(DictationStatus.Transcribing));
        }

        var samples = await StopRecorderAsync(recording);

        if (samples is null)
        {
            return;
        }

        var duration = TimeSpan.FromSeconds((double)samples.Length / AudioSamples.WhisperSampleRate);
        _log.Write($"Recording stopped after {duration.TotalSeconds:F1} s");

        var skipReason = SkipReason(duration, PeakLevel());

        if (skipReason is not null)
        {
            _log.Write($"Clip skipped: {skipReason}");
            Finish(recording, skipReason);
            return;
        }

        await TranscribeAsync(samples, recording, duration);
    }

    /// <summary>
    /// The language to ask the model for: the chosen one when the model lists it, otherwise automatic.
    /// Automatic is null for a model that detects the language, and English for one that can't.
    /// </summary>
    public static string? LanguageFor(ModelInfo model, string? chosen)
    {
        if (chosen is not null && model.Languages.Contains(chosen))
        {
            return chosen;
        }

        return model.DetectsLanguage ? null : model.Languages.Contains("en") ? "en" : model.Languages[0];
    }

    public void Cancel()
    {
        lock (_lock)
        {
            switch (_state.Status)
            {
                case DictationStatus.Recording:
                    var recording = EndRecording();
                    recording.Cancel();
                    _discarding = DiscardAsync(recording);
                    break;

                case DictationStatus.Transcribing when _transcribing is not null:
                    _transcribing.Cancel();
                    _discarding = _transcribing.Stopped;
                    _transcribing = null;
                    break;

                default:
                    return;
            }

            _log.Write("Clip cancelled");
            SetState(new DictationState(DictationStatus.Idle, Strings.Dictation_Cancelled));
        }
    }

    public void Dispose()
    {
        _recorder.Level -= OnLevel;
        _recorder.Samples -= OnSamples;
        _recording?.Timer.Dispose();
    }

    private static string? SkipReason(TimeSpan duration, float peakLevel) =>
        duration < MinDuration ? Strings.Dictation_TooShort
        : peakLevel < SilenceLevel ? Strings.Dictation_NothingHeard
        : null;

    private void OnHookPressed() => _ = PressAsync();

    private void OnHookReleased() => _ = ReleaseAsync();

    /// <summary>Returns the clip, or null after a device failure, which leaves the state Idle.</summary>
    private async Task<float[]?> StopRecorderAsync(Recording recording)
    {
        try
        {
            return await StopAsync(recording);
        }
        catch (AudioDeviceException ex)
        {
            _log.Write($"Recording failed: {ex.Message}");
            Finish(recording, ex.Message);
            return null;
        }
        finally
        {
            recording.MarkStopped();
        }
    }

    private async Task PasteAsync(string text, PasteTarget target)
    {
        var settings = _settings.Load();

        if (!settings.PasteText)
        {
            return;
        }

        try
        {
            await Task.Run(() => _paster.Paste(text, settings.PasteWhereStarted ? target : null));
        }
        catch (Exception ex)
        {
            _log.Write($"Could not paste the text: {ex.Message}");
        }
    }

    /// <summary>Closes a cancelled clip's microphone and drops what it recorded.</summary>
    private async Task DiscardAsync(Recording recording)
    {
        try
        {
            await StopAsync(recording);
        }
        catch (AudioDeviceException)
        {
            // Nothing to keep, and the press that started it already logged a failure to open.
        }
    }

    /// <summary>Waits for the microphone to open, then closes it and returns the clip.</summary>
    private async Task<float[]> StopAsync(Recording recording)
    {
        await recording.Start;

        // Stopping waits for the audio driver, so it runs off the UI thread.
        return await Task.Run(_recorder.Stop);
    }

    /// <summary>Finishes the clip's transcription: only what wasn't transcribed while recording is left.</summary>
    private async Task TranscribeAsync(float[] samples, Recording recording, TimeSpan duration)
    {
        var model = recording.Model;

        try
        {
            var released = Stopwatch.GetTimestamp();
            var text = await recording.Live!.FinishAsync(samples);
            var wait = Stopwatch.GetElapsedTime(released);
            var processing = recording.Processing;

            _log.Write(
                $"Transcribed {duration.TotalSeconds:F1} s with {model.Name} on {_transcriber.Device} in {processing.TotalSeconds:F1} s, " +
                $"done {wait.TotalSeconds:F1} s after release ({recording.Pieces} pieces, {recording.Live.EarlyPieces} while recording, {recording.Live.Previews} previews, {recording.Live.ReusedPreviews} reused)");

            if (text.Length == 0)
            {
                Finish(recording, Strings.Dictation_NoWords);
                return;
            }

            if (!Finish(recording, null))
            {
                return;
            }

            Transcribed?.Invoke(new Transcript(
                text, recording.StartedAt, duration, model.Id, model.Name, processing, _transcriber.UsesGpu));
            await PasteAsync(text, recording.Target);
        }
        catch (OperationCanceledException) when (recording.Cancelled.IsCancellationRequested)
        {
            // Cancel already went back to Idle.
        }
        catch (Exception ex)
        {
            _log.Write($"Transcription failed: {ex.Message}");
            Finish(recording, string.Format(Strings.Dictation_Failed, ex.Message));
        }
    }

    /// <summary>Transcribes one piece of a clip, while it is recorded or after, and counts it in the clip's processing.</summary>
    private async Task<string> TranscribeCountedAsync(Recording recording, float[] piece)
    {
        var started = Stopwatch.GetTimestamp();
        var text = await TranscribePieceAsync(recording, piece);
        recording.AddPiece(Stopwatch.GetElapsedTime(started));

        return text;
    }

    /// <summary>Transcribes a piece of a clip with its model.</summary>
    private async Task<string> TranscribePieceAsync(Recording recording, float[] piece)
    {
        await _preloader.EnsureLoadedAsync(recording.Model, _store.GetPath(recording.Model), CurrentAccelerator(), recording.Cancelled);

        return await _transcriber.TranscribeAsync(piece, recording.Language, recording.Cancelled);
    }

    /// <summary>Transcribes the unfinished piece of a clip for the overlay, letting its pieces use the model first.</summary>
    private async Task<string> PreviewPieceAsync(Recording recording, float[] piece, CancellationToken stop)
    {
        await _preloader.EnsureLoadedAsync(recording.Model, _store.GetPath(recording.Model), CurrentAccelerator(), stop);

        return await _transcriber.TranscribeInBackgroundAsync(piece, recording.Language, stop);
    }

    // Called under _lock.
    private Recording EndRecording()
    {
        var recording = _recording!;
        _recording = null;
        recording.Timer.Dispose();

        return recording;
    }

    private void OnLevel(float level)
    {
        lock (_levelLock)
        {
            _peakLevel = Math.Max(_peakLevel, level);
        }

        LevelChanged?.Invoke(level);
    }

    private void OnSamples(float[] samples) => _capturing?.Add(samples);

    private float PeakLevel()
    {
        lock (_levelLock)
        {
            return _peakLevel;
        }
    }

    private async Task PreloadAsync()
    {
        var model = await Task.Run(ActiveModel);

        await _preloader.LoadAsync(model, model is null ? null : _store.GetPath(model), CurrentAccelerator());
    }

    private Accelerator CurrentAccelerator() => _settings.Load().UseGpu ? Accelerator.Gpu : Accelerator.Cpu;

    private ModelInfo? ActiveModel() => _catalog.FindDownloaded(_store, _settings.Load().ActiveModelId);

    /// <summary>
    /// Ends a released clip and goes back to Idle, unless it was cancelled: then Cancel already did,
    /// and a new clip may be under way. Returns false for a cancelled clip.
    /// </summary>
    private bool Finish(Recording recording, string? message)
    {
        lock (_lock)
        {
            if (recording.Cancelled.IsCancellationRequested)
            {
                return false;
            }

            _transcribing = null;
            SetState(Idle(message));

            return true;
        }
    }

    /// <summary>Idle after a clip that produced no text because of <paramref name="message"/>, or after one that worked.</summary>
    private static DictationState Idle(string? message) =>
        new(DictationStatus.Idle, message, Failed: message is not null);

    // Called under _lock, so state changes are raised in order.
    private void SetState(DictationState state)
    {
        _state = state;

        // Esc cancels a clip, and is left alone for other apps the rest of the time.
        _hook.CatchEscape(state.Status != DictationStatus.Idle);
        StateChanged?.Invoke(state);
    }

    /// <summary>
    /// A clip being recorded: the task that opens the microphone, the timer that ends it, its transcription,
    /// and where its text goes.
    /// </summary>
    private sealed class Recording(ModelInfo model, string? language, DateTimeOffset startedAt, ITimer timer, PasteTarget target)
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

        public void AddPiece(TimeSpan processing)
        {
            Interlocked.Add(ref _processingTicks, processing.Ticks);
            Interlocked.Increment(ref _pieces);
        }

        public DateTimeOffset StartedAt { get; } = startedAt;

        public ITimer Timer { get; } = timer;

        /// <summary>The window in front when the hotkey went down, where the text is pasted.</summary>
        public PasteTarget Target { get; } = target;

        /// <summary>Set by Cancel. A model that is already running still finishes; its text is dropped.</summary>
        public CancellationToken Cancelled => _cancellation.Token;

        public void Cancel() => _cancellation.Cancel();

        /// <summary>Completes once the microphone is closed after a release, however that went.</summary>
        public Task Stopped => _stopped.Task;

        public void MarkStopped() => _stopped.TrySetResult();
    }
}
