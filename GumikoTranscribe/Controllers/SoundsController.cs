using System.IO;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

/// <summary>
/// Plays the start sound when recording starts and the stop sound when it ends, cancelled or not. A chosen file
/// that can no longer be played, such as one deleted since, falls back to the app's own sound.
/// </summary>
public sealed class SoundsController : ISoundsController
{
    private readonly IDictationController _dictation;
    private readonly ISettingsStore _settings;
    private readonly ISoundPlayer _player;
    private readonly IAppLog _log;
    private readonly object _lock = new();
    private DictationStatus _status = DictationStatus.Idle;
    private SoundsState _shown;

    // Sounds play one after another, in order, off the thread that changed the state.
    private Task _queue = Task.CompletedTask;

    public SoundsController(IDictationController dictation, ISettingsStore settings, ISoundPlayer player, IAppLog log)
    {
        _dictation = dictation;
        _settings = settings;
        _player = player;
        _log = log;

        _shown = StateOf(settings.Load());
        settings.Changed += OnSettingsChanged;
    }

    public event EventHandler? Changed;

    /// <summary>Completes once the sounds asked for so far have started.</summary>
    public Task Played
    {
        get
        {
            lock (_lock)
            {
                return _queue;
            }
        }
    }

    public void Start() => _dictation.StateChanged += OnStateChanged;

    public Task<SoundsState> GetAsync() => Task.Run(() => StateOf(_settings.Load()));

    public Task SetEnabledAsync(bool enabled) => _settings.SaveAsync(
        _log,
        current => current with { PlaySounds = enabled },
        enabled ? "Playing sounds" : "Not playing sounds");

    public Task SetVolumeAsync(int volume)
    {
        volume = Math.Clamp(volume, 0, 100);

        return _settings.SaveAsync(_log, current => current with { SoundVolume = volume }, $"Sound volume set to {volume}%");
    }

    public Task<bool> SetFileAsync(SoundCue cue, string? file) => Task.Run(() =>
    {
        if (file is not null)
        {
            try
            {
                _player.Check(file);
            }
            catch (SoundFileException ex)
            {
                _log.Write($"Can't use {Path.GetFileName(file)} as the {Name(cue)} sound: {ex.Message}");

                return false;
            }
        }

        _settings.Update(current => cue == SoundCue.Start
            ? current with { StartSoundFile = file }
            : current with { StopSoundFile = file });
        _log.Write($"The {Name(cue)} sound is now {(file is null ? "the default" : Path.GetFileName(file))}");

        return true;
    });

    public Task PlayAsync(SoundCue cue) => Enqueue(cue);

    private void OnStateChanged(DictationState state)
    {
        DictationStatus was;

        lock (_lock)
        {
            was = _status;
            _status = state.Status;
        }

        var cue = state.Status == DictationStatus.Recording && was != DictationStatus.Recording ? SoundCue.Start
            : was == DictationStatus.Recording && state.Status != DictationStatus.Recording ? SoundCue.Stop
            : (SoundCue?)null;

        if (cue is not null && _settings.Load().PlaySounds)
        {
            _ = Enqueue(cue.Value);
        }
    }

    private Task Enqueue(SoundCue cue)
    {
        lock (_lock)
        {
            return _queue = _queue.ContinueWith(_ => Play(cue), TaskScheduler.Default);
        }
    }

    private void Play(SoundCue cue)
    {
        var sound = cue == SoundCue.Start ? Sound.Start : Sound.Stop;
        var settings = _settings.Load();
        var file = FileOf(settings, cue);
        var volume = settings.SoundVolume / 100.0;

        try
        {
            try
            {
                _player.Play(sound, file, volume);
            }
            catch (SoundFileException ex) when (file is not null)
            {
                _log.Write($"Could not play {Path.GetFileName(file)}, so the default {Name(cue)} sound played: {ex.Message}");
                _player.Play(sound, null, volume);
            }
        }
        catch (AudioDeviceException ex)
        {
            _log.Write($"Could not play the {Name(cue)} sound: {ex.Message}");
        }
    }

    private void OnSettingsChanged(AppSettings settings)
    {
        var state = StateOf(settings);

        lock (_lock)
        {
            if (state == _shown)
            {
                return;
            }

            _shown = state;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static SoundsState StateOf(AppSettings settings) =>
        new(settings.PlaySounds, settings.StartSoundFile, settings.StopSoundFile, settings.SoundVolume);

    private static string? FileOf(AppSettings settings, SoundCue cue) =>
        cue == SoundCue.Start ? settings.StartSoundFile : settings.StopSoundFile;

    private static string Name(SoundCue cue) => cue == SoundCue.Start ? "start" : "stop";
}
