using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.Overlay;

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
    /// The most of the text so far that is kept; the start is cut so the latest words stay in view. More than the
    /// overlay's few lines show, so the view decides where the text starts, and a long clip stays cheap to lay out.
    /// </summary>
    public const int MaxPartialLength = 400;

    private readonly IDictationController _dictation;
    private readonly UiThread _ui = new();
    private readonly LevelMeter _meter = new();

    // Sound has come in since the clip started. Read on the capture thread.
    private volatile bool _heard;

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
    [NotifyPropertyChangedFor(nameof(ShowsLoadingNote), nameof(IsStartingMicrophone), nameof(ShowsBars))]
    public partial bool IsRecording { get; private set; }

    /// <summary>Sound has come in since the clip started.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStartingMicrophone), nameof(ShowsBars))]
    public partial bool HasSound { get; private set; }

    /// <summary>
    /// Recording, but no sound has come in yet: a spinner and a note show in the pill instead of the bars. Bluetooth
    /// headsets can take a few seconds to start their microphone.
    /// </summary>
    public bool IsStartingMicrophone => IsRecording && !HasSound;

    /// <summary>Recording, and the microphone has started: the bars show.</summary>
    public bool ShowsBars => IsRecording && HasSound;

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
    public IReadOnlyList<LevelBar> Bars => _meter.Bars;

    /// <summary>The close button: drops the clip, so nothing is typed, or closes an error.</summary>
    [RelayCommand]
    private void Cancel()
    {
        if (IsFailed)
        {
            Dismiss();
        }
        else
        {
            _dictation.Cancel();
        }
    }

    /// <summary>Hides the error shown after a failed clip.</summary>
    public void Dismiss()
    {
        if (IsFailed)
        {
            IsFailed = false;
            Error = null;
            IsVisible = IsRecording || IsTranscribing;
        }
    }

    /// <summary>Takes a level from any thread; the average since the last <see cref="Tick"/> is drawn.</summary>
    public void AddLevel(float level)
    {
        _meter.Add(level);

        // A microphone still starting sends nothing, or packets marked silent, which come in as exactly 0.
        if (level > 0 && !_heard)
        {
            _heard = true;
            _ui.Run(() => HasSound = IsRecording);
        }
    }

    /// <summary>Moves the bars toward the latest level, smoothed. Call on the UI thread about every 30 ms.</summary>
    public void Tick() => _meter.Tick();

    /// <summary>Loudness on a decibel scale, so quiet speech still moves the bars.</summary>
    public static double Scale(float level) => LevelMeter.Scale(level);

    private void Show(DictationState state)
    {
        var recording = state.Status == DictationStatus.Recording;

        if (recording && !IsRecording)
        {
            _meter.Reset();
            _heard = false;
            HasSound = false;        }

        // Every clip ends in Idle, so the next one starts without text.
        if (state.Status == DictationStatus.Idle)
        {
            Partial = null;
        }

        IsRecording = recording;
        IsTranscribing = state.Status == DictationStatus.Transcribing;
        Error = state.Failed ? state.Message : null;
        IsFailed = state.Failed;
        IsVisible = IsRecording || IsTranscribing || IsFailed;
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
}
