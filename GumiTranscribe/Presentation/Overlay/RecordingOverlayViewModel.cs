using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumiTranscribe.Controllers;

namespace GumiTranscribe.Presentation.Overlay;

/// <summary>
/// The small popup shown from pressing the hotkey until the text is ready: while recording, a row of bars,
/// tallest in the middle, that grows and shrinks with the voice, each sound spreading from the middle outward;
/// then a spinner while transcribing.
/// Text transcribed while speaking shows above it as it comes in.
/// When a clip fails, it shows why until <see cref="Dismiss"/> is called.
/// </summary>
public sealed partial class RecordingOverlayViewModel : ObservableObject
{
    /// <summary>
    /// Levels at or under this many decibels draw an empty bar, and <see cref="CeilingDecibels"/> a full one.
    /// A quiet room sits near the floor; normal speech fills about two thirds.
    /// </summary>
    private const double FloorDecibels = -45;

    private const double CeilingDecibels = -14;

    /// <summary>Share of the gap to a louder level closed each tick: rises quickly when speaking starts.</summary>
    private const double Attack = 0.45;

    /// <summary>Share of the gap to a quieter level closed each tick: falls slowly, so pauses between words don't flicker.</summary>
    private const double Release = 0.12;

    /// <summary>
    /// The most of the text so far that is kept; the start is cut so the latest words stay in view. More than the
    /// overlay's few lines show, so the view decides where the text starts, and a long clip stays cheap to lay out.
    /// </summary>
    public const int MaxPartialLength = 400;

    /// <summary>Each bar's height at full level, a soft hill so the row reads as one shape.</summary>
    private static readonly double[] _profile = [0.4, 0.55, 0.72, 0.88, 1, 0.88, 0.72, 0.55, 0.4];

    /// <summary>Ticks a level takes to move one bar out from the middle, so each sound ripples outward.</summary>
    private const int RippleLag = 2;

    /// <summary>The most each bar dips below its level as it wobbles on its own, so the row looks alive, not stamped.</summary>
    private const double Wobble = 0.3;

    private static readonly int Middle = _profile.Length / 2;

    // Recent smoothed levels, newest first: the middle bar draws the newest, the outer ones older.
    private readonly double[] _history = new double[Middle * RippleLag + 1];

    private readonly IDictationController _dictation;
    private readonly UiThread _ui = new();
    private readonly object _levelLock = new();
    private double _levelSum;
    private int _levelCount;

    // The smoothed level, 0 to 1, that the bars are drawn from. UI thread only.
    private double _envelope;

    // Ticks since the clip started, for the wobble. UI thread only.
    private long _time;

    public RecordingOverlayViewModel(IDictationController dictation)
    {
        _dictation = dictation;
        Show(dictation.State);
        IsLoadingModel = dictation.LoadingModelId is not null;

        Translator.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(TranscribingText));
        dictation.LoadingChanged += () => _ui.Run(() => IsLoadingModel = _dictation.LoadingModelId is not null);
        dictation.StateChanged += state => _ui.Run(() => Show(state));
        dictation.LevelChanged += AddLevel;
        dictation.PartialTranscribed += text => _ui.Run(() => ShowPartial(text));
    }

    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLoadingNote))]
    public partial bool IsRecording { get; private set; }

    [ObservableProperty]
    public partial bool IsTranscribing { get; private set; }

    [ObservableProperty]
    public partial bool IsFailed { get; private set; }

    /// <summary>The model is still loading, so transcribing waits for it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TranscribingText), nameof(ShowsLoadingNote))]
    public partial bool IsLoadingModel { get; private set; }

    /// <summary>Recording while the model loads: a note above the bars says the text will take longer.</summary>
    public bool ShowsLoadingNote => IsRecording && IsLoadingModel;

    /// <summary>What shows beside the spinner after the clip is recorded.</summary>
    public string TranscribingText => IsLoadingModel ? Strings.Overlay_LoadingModel : Strings.Status_Transcribing;

    /// <summary>A clip was just transcribed: a check shows for a moment, until <see cref="Dismiss"/>.</summary>
    [ObservableProperty]
    public partial bool IsDone { get; private set; }

    /// <summary>Why the last clip failed, while <see cref="IsFailed"/>.</summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>The end of the clip's text so far, while recording or transcribing. Null when there is none yet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPartial), nameof(PartialFinished), nameof(PartialUnfinished))]
    public partial PartialText? Partial { get; private set; }

    public bool HasPartial => Partial is not null;

    /// <summary>The text that won't change any more.</summary>
    public string PartialFinished => Partial?.Finished ?? "";

    /// <summary>The preview of what is still being said, after a space when it follows finished text.</summary>
    public string PartialUnfinished =>
        Partial is { Finished.Length: > 0, Unfinished.Length: > 0 } ? " " + Partial.Unfinished : Partial?.Unfinished ?? "";

    /// <summary>Left to right. Each bar's <see cref="LevelBar.Value"/> is 0 to 1.</summary>
    public IReadOnlyList<LevelBar> Bars { get; } = _profile.Select(_ => new LevelBar()).ToArray();

    /// <summary>The close button: drops the clip, so nothing is typed, or closes an error.</summary>
    [RelayCommand]
    private void Cancel()
    {
        if (IsFailed || IsDone)
        {
            Dismiss();
        }
        else
        {
            _dictation.Cancel();
        }
    }

    /// <summary>Hides the error shown after a failed clip, or the check after one that worked.</summary>
    public void Dismiss()
    {
        if (IsFailed || IsDone)
        {
            IsFailed = false;
            IsDone = false;
            Error = null;
            IsVisible = IsRecording || IsTranscribing;
        }
    }

    /// <summary>Takes a level from any thread; the average since the last <see cref="Tick"/> is drawn.</summary>
    public void AddLevel(float level)
    {
        lock (_levelLock)
        {
            _levelSum += level;
            _levelCount++;
        }
    }

    /// <summary>Moves the bars toward the latest level, smoothed. Call on the UI thread about every 30 ms.</summary>
    public void Tick()
    {
        var target = Scale((float)TakeLevel());
        _envelope += (target - _envelope) * (target > _envelope ? Attack : Release);

        Array.Copy(_history, 0, _history, 1, _history.Length - 1);
        _history[0] = _envelope;
        _time++;

        for (var i = 0; i < Bars.Count; i++)
        {
            var distance = Math.Abs(i - Middle);
            Bars[i].Value = _history[distance * RippleLag] * _profile[i] * (1 - Wobble * Wave(i));
        }
    }

    // 0 to 1, a different speed and start for each bar, so neighbours don't move together.
    private double Wave(int bar)
    {
        var speed = 0.17 + 0.11 * ((bar * 5) % _profile.Length) / _profile.Length;

        return 0.5 + 0.5 * Math.Sin(_time * speed + bar * 2.3);
    }

    /// <summary>Loudness on a decibel scale, so quiet speech still moves the bars.</summary>
    public static double Scale(float level)
    {
        if (level <= 0)
        {
            return 0;
        }

        var decibels = 20 * Math.Log10(level);

        return Math.Clamp((decibels - FloorDecibels) / (CeilingDecibels - FloorDecibels), 0, 1);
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

            _envelope = 0;
            _time = 0;
            Array.Clear(_history);
            TakeLevel();
        }

        // Every clip ends in Idle, so the next one starts without text.
        if (state.Status == DictationStatus.Idle)
        {
            Partial = null;
        }

        // Transcribed with nothing to report: not cancelled, failed or too short, which all come with a message.
        var done = IsTranscribing && state is { Status: DictationStatus.Idle, Message: null };

        IsRecording = recording;
        IsTranscribing = state.Status == DictationStatus.Transcribing;
        IsDone = done;
        Error = state.Failed ? state.Message : null;
        IsFailed = state.Failed;
        IsVisible = IsRecording || IsTranscribing || IsFailed || IsDone;
    }

    private void ShowPartial(PartialText text)
    {
        if (IsRecording || IsTranscribing)
        {
            Partial = Tail(text);
        }
    }

    /// <summary>
    /// The end of <paramref name="text"/>, at most <see cref="MaxPartialLength"/> long counting the space between its
    /// parts, starting at a word. Finished text is cut first. Null when it is empty.
    /// </summary>
    public static PartialText? Tail(PartialText text)
    {
        var gap = text.Finished.Length > 0 && text.Unfinished.Length > 0 ? 1 : 0;
        var length = text.Finished.Length + gap + text.Unfinished.Length;

        if (length == 0)
        {
            return null;
        }

        if (length <= MaxPartialLength)
        {
            return text;
        }

        // Room for the ellipsis.
        var cut = length - (MaxPartialLength - 1);

        return cut < text.Finished.Length
            ? text with { Finished = "…" + FromWord(text.Finished[cut..]) }
            : new PartialText("", "…" + FromWord(text.Unfinished[(cut - text.Finished.Length - gap)..]));
    }

    // Drops the partial word at the start of a cut.
    private static string FromWord(string text) => text.IndexOf(' ') is var space and >= 0 ? text[(space + 1)..] : text;

    // The average level since the last call, which starts a new average.
    private double TakeLevel()
    {
        lock (_levelLock)
        {
            var level = _levelCount == 0 ? 0 : _levelSum / _levelCount;
            _levelSum = 0;
            _levelCount = 0;

            return level;
        }
    }

}

public sealed partial class LevelBar : ObservableObject
{
    [ObservableProperty]
    public partial double Value { get; set; }
}
