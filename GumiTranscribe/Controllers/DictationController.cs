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

    public DictationController(
        IKeyboardHook hook,
        IAudioRecorder recorder,
        ITranscriber transcriber,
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
        _settings = settings;
        _catalog = catalog;
        _store = store;
        _models = models;
        _paster = paster;
        _log = log;
        _time = time ?? TimeProvider.System;
        _preloader = new ModelPreloader(transcriber, settings, log);

        _recorder.Level += OnLevel;
    }

    public event Action<DictationState>? StateChanged;

    public event Action<float>? LevelChanged;

    public event Action<Transcript>? Transcribed;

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
                SetIdle("Download a model on the Models tab first.");
                return;
            }

            lock (_levelLock)
            {
                _peakLevel = 0;
            }

            var microphoneId = _settings.Load().MicrophoneId;
            var discarding = _discarding;

            // Opening the device can take a moment, so it runs off the UI thread. Release waits for it.
            recording = new Recording(
                Task.Run(async () =>
                {
                    await discarding;
                    _recorder.Start(microphoneId);
                }),
                model,
                _time.GetUtcNow(),
                _time.CreateTimer(_ => _ = ReleaseAsync(), null, MaxDuration, Timeout.InfiniteTimeSpan));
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
                    SetIdle(ex.Message);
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
            SetState(new DictationState(DictationStatus.Idle, "Cancelled."));
        }
    }

    public void Dispose()
    {
        _recorder.Level -= OnLevel;
        _recording?.Timer.Dispose();
    }

    private static string? SkipReason(TimeSpan duration, float peakLevel) =>
        duration < MinDuration ? "Too short. Hold the hotkey while you speak."
        : peakLevel < SilenceLevel ? "Nothing was heard. Check the microphone in Settings."
        : null;

    private void OnHookPressed() => _ = PressAsync();

    private void OnHookReleased() => _ = ReleaseAsync();

    /// <summary>Returns the clip, or null after a device failure, which leaves the state Idle.</summary>
    private async Task<float[]?> StopRecorderAsync(Recording recording)
    {
        try
        {
            await recording.Start;

            // Stopping waits for the audio driver and resamples the whole clip, so it runs off the UI thread.
            return await Task.Run(_recorder.Stop);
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

    private async Task PasteAsync(string text)
    {
        if (!_settings.Load().PasteText)
        {
            return;
        }

        try
        {
            await Task.Run(() => _paster.Paste(text));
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
            await recording.Start;
            await Task.Run(_recorder.Stop);
        }
        catch (AudioDeviceException)
        {
            // Nothing to keep, and the press that started it already logged a failure to open.
        }
    }

    private async Task TranscribeAsync(float[] samples, Recording recording, TimeSpan duration)
    {
        var model = recording.Model;

        try
        {
            await _transcriber.LoadAsync(_store.GetPath(model), CurrentAccelerator(), recording.Cancelled);

            var wanted = _settings.Load().Language;
            var language = LanguageFor(model, wanted);

            if (wanted is not null && language != wanted)
            {
                _log.Write($"{model.Name} doesn't transcribe '{wanted}', using {language ?? "automatic"} instead");
            }

            var started = Stopwatch.GetTimestamp();
            var text = await _transcriber.TranscribeAsync(samples, language, recording.Cancelled);
            var processing = Stopwatch.GetElapsedTime(started);

            _log.Write($"Transcribed {duration.TotalSeconds:F1} s with {model.Name} on {_transcriber.Device} in {processing.TotalSeconds:F1} s");

            if (text.Length == 0)
            {
                Finish(recording, "No words were recognized.");
                return;
            }

            if (!Finish(recording, null))
            {
                return;
            }

            Transcribed?.Invoke(new Transcript(
                text, recording.StartedAt, duration, model.Id, model.Name, processing, _transcriber.UsesGpu));
            await PasteAsync(text);
        }
        catch (OperationCanceledException) when (recording.Cancelled.IsCancellationRequested)
        {
            // Cancel already went back to Idle.
        }
        catch (Exception ex)
        {
            _log.Write($"Transcription failed: {ex.Message}");
            Finish(recording, $"Transcription failed: {ex.Message}");
        }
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
            SetState(new DictationState(DictationStatus.Idle, message));

            return true;
        }
    }

    private void SetIdle(string? message)
    {
        lock (_lock)
        {
            SetState(new DictationState(DictationStatus.Idle, message));
        }
    }

    // Called under _lock, so state changes are raised in order.
    private void SetState(DictationState state)
    {
        _state = state;
        StateChanged?.Invoke(state);
    }

    /// <summary>A clip being recorded: the task that opens the microphone, and the timer that ends it.</summary>
    private sealed class Recording(Task start, ModelInfo model, DateTimeOffset startedAt, ITimer timer)
    {
        private readonly CancellationTokenSource _cancellation = new();
        private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Start { get; } = start;

        public ModelInfo Model { get; } = model;

        public DateTimeOffset StartedAt { get; } = startedAt;

        public ITimer Timer { get; } = timer;

        /// <summary>Set by Cancel. A model that is already running still finishes; its text is dropped.</summary>
        public CancellationToken Cancelled => _cancellation.Token;

        public void Cancel() => _cancellation.Cancel();

        /// <summary>Completes once the microphone is closed after a release, however that went.</summary>
        public Task Stopped => _stopped.Task;

        public void MarkStopped() => _stopped.TrySetResult();
    }
}
