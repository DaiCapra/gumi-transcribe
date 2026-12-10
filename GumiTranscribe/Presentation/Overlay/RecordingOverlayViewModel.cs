using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumiTranscribe.Controllers;

namespace GumiTranscribe.Presentation.Overlay;

/// <summary>
/// The small popup shown from pressing the hotkey until the text is ready: while recording, a row of bars
/// that scroll from right to left as the microphone level comes in; then a spinner while transcribing.
/// </summary>
public sealed partial class RecordingOverlayViewModel : ObservableObject
{
    public const int BarCount = 8;

    /// <summary>Levels at or under this many decibels draw an empty bar; 0 dB draws a full one.</summary>
    private const double FloorDecibels = -50;

    private readonly IDictationController _dictation;
    private readonly SynchronizationContext? _uiContext = SynchronizationContext.Current;
    private readonly object _levelLock = new();
    private float _pendingLevel;

    public RecordingOverlayViewModel(IDictationController dictation)
    {
        _dictation = dictation;
        Bars = new ObservableCollection<LevelBar>(Enumerable.Range(0, BarCount).Select(_ => new LevelBar()));
        Show(dictation.State);

        dictation.StateChanged += state => OnUiThread(() => Show(state));
        dictation.LevelChanged += AddLevel;
    }

    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    [ObservableProperty]
    public partial bool IsRecording { get; private set; }

    [ObservableProperty]
    public partial bool IsTranscribing { get; private set; }

    /// <summary>Oldest first. Each bar's <see cref="LevelBar.Value"/> is 0 to 1.</summary>
    public ObservableCollection<LevelBar> Bars { get; }

    /// <summary>The close button: drops the clip, so nothing is typed.</summary>
    [RelayCommand]
    private void Cancel() => _dictation.Cancel();

    /// <summary>Takes a level from any thread; the loudest one since the last <see cref="Tick"/> is drawn.</summary>
    public void AddLevel(float level)
    {
        lock (_levelLock)
        {
            _pendingLevel = Math.Max(_pendingLevel, level);
        }
    }

    /// <summary>Moves the bars one step left and draws the newest level on the right. Call on the UI thread.</summary>
    public void Tick()
    {
        float level;

        lock (_levelLock)
        {
            level = _pendingLevel;
            _pendingLevel = 0;
        }

        for (var i = 0; i < Bars.Count - 1; i++)
        {
            Bars[i].Value = Bars[i + 1].Value;
        }

        Bars[^1].Value = Scale(level);
    }

    /// <summary>Loudness on a decibel scale, so quiet speech still moves the bars.</summary>
    public static double Scale(float level)
    {
        if (level <= 0)
        {
            return 0;
        }

        var decibels = 20 * Math.Log10(level);

        return Math.Clamp((decibels - FloorDecibels) / -FloorDecibels, 0, 1);
    }

    private void Show(DictationState state)
    {
        var recording = state.Status == DictationStatus.Recording;

        if (recording && !IsRecording)
        {
            foreach (var bar in Bars)
            {
                bar.Value = 0;
            }

            lock (_levelLock)
            {
                _pendingLevel = 0;
            }
        }

        IsRecording = recording;
        IsTranscribing = state.Status == DictationStatus.Transcribing;
        IsVisible = IsRecording || IsTranscribing;
    }

    private void OnUiThread(Action action)
    {
        if (_uiContext is null || _uiContext == SynchronizationContext.Current)
        {
            action();
        }
        else
        {
            _uiContext.Post(_ => action(), null);
        }
    }
}

public sealed partial class LevelBar : ObservableObject
{
    [ObservableProperty]
    public partial double Value { get; set; }
}
