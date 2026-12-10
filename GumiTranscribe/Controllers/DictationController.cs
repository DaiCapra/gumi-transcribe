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
    private readonly TimeProvider _time;
    private readonly IAppLog _log;
    private readonly object _lock = new();

    // Separate from _lock: the capture thread takes it for every buffer, and stopping the recorder
    // under _lock waits for the capture thread to finish.
    private readonly object _levelLock = new();

    private DictationState _state = new(DictationStatus.Idle);
    private ModelInfo? _recordingModel;
    private Task? _recordingStart;
    private DateTimeOffset _recordingStartedAt;
    private float _peakLevel;
    private ITimer? _maxDurationTimer;
    private (string? Path, Accelerator Accelerator) _wanted;
    private string? _loadingModelId;
    private int _loadGeneration;

    public DictationController(
        IKeyboardHook hook,
        IAudioRecorder recorder,
        ITranscriber transcriber,
        ISettingsStore settings,
        IModelCatalog catalog,
        IModelStore store,
        IModelsController models,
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
        _log = log;
        _time = time ?? TimeProvider.System;

        _recorder.Level += OnLevel;
    }

    public event Action<DictationState>? StateChanged;

    public event Action<float>? LevelChanged;

    public event Action<Transcript>? Transcribed;

    public event Action? LoadingChanged;

    public string? LoadingModelId
    {
        get
        {
            lock (_lock)
            {
                return _loadingModelId;
            }
        }
    }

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
        _settings.Changed += changed => _ = PreloadAsync();
        _ = PreloadAsync();
    }

    public async Task PressAsync()
    {
        string? microphoneId;
        Task start;

        lock (_lock)
        {
            if (_state.Status != DictationStatus.Idle)
            {
                return;
            }

            var model = ActiveModel();

            if (model is null)
            {
                SetState(new DictationState(DictationStatus.Idle, "Download a model on the Models tab first."));
                return;
            }

            lock (_levelLock)
            {
                _peakLevel = 0;
            }

            microphoneId = _settings.Load().MicrophoneId;

            // Opening the device can take a moment, so it runs off the UI thread. Release waits for it.
            start = Task.Run(() => _recorder.Start(microphoneId));
            _recordingStart = start;
            _recordingModel = model;
            _recordingStartedAt = _time.GetUtcNow();
            _maxDurationTimer = _time.CreateTimer(_ => _ = ReleaseAsync(), null, MaxDuration, Timeout.InfiniteTimeSpan);
            SetState(new DictationState(DictationStatus.Recording));
        }

        try
        {
            await start;
            _log.Write("Recording started");
        }
        catch (AudioDeviceException ex)
        {
            _log.Write($"Could not start recording: {ex.Message}");

            lock (_lock)
            {
                // Release may already have handled it.
                if (_recordingStart == start && _state.Status == DictationStatus.Recording)
                {
                    StopTimer();
                    SetState(new DictationState(DictationStatus.Idle, ex.Message));
                }
            }
        }
    }

    public async Task ReleaseAsync()
    {
        Task start;
        ModelInfo model;
        DateTimeOffset recordedAt;

        lock (_lock)
        {
            if (_state.Status != DictationStatus.Recording)
            {
                return;
            }

            StopTimer();
            start = _recordingStart!;
            model = _recordingModel!;
            recordedAt = _recordingStartedAt;

            // Busy from here, so a new press waits until this clip is done.
            SetState(new DictationState(DictationStatus.Transcribing));
        }

        float[] samples;

        try
        {
            await start;

            // Stopping waits for the audio driver and resamples the whole clip, so it runs off the UI thread.
            samples = await Task.Run(_recorder.Stop);
        }
        catch (AudioDeviceException ex)
        {
            _log.Write($"Recording failed: {ex.Message}");
            SetIdle(ex.Message);
            return;
        }

        var duration = TimeSpan.FromSeconds((double)samples.Length / AudioSamples.WhisperSampleRate);
        float peakLevel;

        lock (_levelLock)
        {
            peakLevel = _peakLevel;
        }

        _log.Write($"Recording stopped after {duration.TotalSeconds:F1} s");

        var skipReason = duration < MinDuration ? "Too short. Hold the hotkey while you speak."
            : peakLevel < SilenceLevel ? "Nothing was heard. Check the microphone in Settings."
            : null;

        if (skipReason is not null)
        {
            _log.Write($"Clip skipped: {skipReason}");
            SetIdle(skipReason);
            return;
        }

        try
        {
            await _transcriber.LoadAsync(_store.GetPath(model), CurrentAccelerator());

            var wanted = _settings.Load().Language;
            var language = LanguageFor(model, wanted);

            if (wanted is not null && language != wanted)
            {
                _log.Write($"{model.Name} doesn't transcribe '{wanted}', using {language ?? "automatic"} instead");
            }

            var started = Stopwatch.GetTimestamp();
            var text = await _transcriber.TranscribeAsync(samples, language);
            var processing = Stopwatch.GetElapsedTime(started);

            _log.Write($"Transcribed {duration.TotalSeconds:F1} s with {model.Name} on {_transcriber.Device} in {processing.TotalSeconds:F1} s");

            if (text.Length == 0)
            {
                SetIdle("No words were recognized.");
                return;
            }

            SetIdle(null);
            Transcribed?.Invoke(new Transcript(text, recordedAt, duration, model.Id, model.Name, processing, _transcriber.UsesGpu));
        }
        catch (Exception ex)
        {
            _log.Write($"Transcription failed: {ex.Message}");
            SetIdle($"Transcription failed: {ex.Message}");
        }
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

    public void Dispose()
    {
        _recorder.Level -= OnLevel;
        _maxDurationTimer?.Dispose();
    }

    private void OnHookPressed() => _ = PressAsync();

    private void OnHookReleased() => _ = ReleaseAsync();

    // Called under _lock.
    private void StopTimer()
    {
        _maxDurationTimer?.Dispose();
        _maxDurationTimer = null;
    }

    private void OnLevel(float level)
    {
        lock (_levelLock)
        {
            _peakLevel = Math.Max(_peakLevel, level);
        }

        LevelChanged?.Invoke(level);
    }

    /// <summary>Loads the active model ahead of time, so the first clip after starting or switching models isn't slow.</summary>
    private async Task PreloadAsync()
    {
        var model = await Task.Run(ActiveModel);
        var path = model is null ? null : _store.GetPath(model);
        var accelerator = CurrentAccelerator();

        // Models raise Changed many times a second while downloading, and settings change for unrelated
        // reasons; only act when the model or the accelerator changes.
        int generation;
        lock (_lock)
        {
            if (_wanted == (path, accelerator))
            {
                return;
            }

            _wanted = (path, accelerator);
            generation = ++_loadGeneration;
        }

        SetLoading(generation, model?.Id);

        try
        {
            if (model is null)
            {
                await _transcriber.UnloadAsync();
                return;
            }

            var started = Stopwatch.GetTimestamp();
            await _transcriber.LoadAsync(path!, accelerator);
            _log.Write($"Loaded {model.Name} on {_transcriber.Device} in {Stopwatch.GetElapsedTime(started).TotalSeconds:F1} s");
        }
        catch (Exception ex)
        {
            _log.Write($"Could not load {model?.Name}: {ex.Message}");

            lock (_lock)
            {
                _wanted = default;
            }
        }
        finally
        {
            // A newer load may have started meanwhile; it clears its own.
            SetLoading(generation, null);
        }
    }

    // Only the latest load sets the loading model, so an older one finishing late does not clear it.
    private void SetLoading(int generation, string? modelId)
    {
        lock (_lock)
        {
            if (generation != _loadGeneration || _loadingModelId == modelId)
            {
                return;
            }

            _loadingModelId = modelId;
        }

        LoadingChanged?.Invoke();
    }

    private Accelerator CurrentAccelerator() => _settings.Load().UseGpu ? Accelerator.Gpu : Accelerator.Cpu;

    private ModelInfo? ActiveModel()
    {
        var id = _settings.Load().ActiveModelId;
        var model = _catalog.Models.FirstOrDefault(m => m.Id == id);

        return model is not null && _store.IsDownloaded(model) ? model : null;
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
}
