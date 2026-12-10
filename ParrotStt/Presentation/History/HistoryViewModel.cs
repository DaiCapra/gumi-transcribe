using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ParrotStt.Controllers;

namespace ParrotStt.Presentation.History;

/// <summary>
/// Shows what the dictation is doing and the latest transcript. The transcript is only held here,
/// in memory; it is lost when the app closes.
/// </summary>
public sealed partial class HistoryViewModel : LoadableViewModel
{
    private readonly IDictationController _dictation;
    private readonly IHotKeyController _hotKey;
    private readonly SynchronizationContext? _context;
    private DictationState _state;
    private string _hotKeyDisplay = "";

    public HistoryViewModel(IDictationController dictation, IHotKeyController hotKey)
    {
        _dictation = dictation;
        _hotKey = hotKey;
        _context = SynchronizationContext.Current;
        _state = dictation.State;

        _dictation.StateChanged += state => OnUiThread(() => Show(state));
        _dictation.Transcribed += transcript => OnUiThread(() => Show(transcript));
        _hotKey.Changed += (_, _) => OnUiThread(async () => await RefreshHotKeyAsync());
    }

    [ObservableProperty]
    public partial string Status { get; private set; } = "";

    [ObservableProperty]
    public partial bool IsRecording { get; private set; }

    [ObservableProperty]
    public partial bool IsTranscribing { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    [NotifyCanExecuteChangedFor(nameof(CopyCommand))]
    public partial string? ResultText { get; private set; }

    [ObservableProperty]
    public partial string ResultDetails { get; private set; } = "";

    public bool HasResult => ResultText is not null;

    protected override Task LoadContentAsync() => RefreshHotKeyAsync();

    /// <summary>The hold-to-talk button went down. Does the same as pressing the hotkey.</summary>
    public Task PressAsync() => _dictation.PressAsync();

    public Task ReleaseAsync() => _dictation.ReleaseAsync();

    [RelayCommand(CanExecute = nameof(HasResult))]
    private void Copy() => Clipboard.SetText(ResultText!);

    private async Task RefreshHotKeyAsync()
    {
        _hotKeyDisplay = (await _hotKey.GetCurrentAsync()).Display;
        Show(_state);
    }

    private void Show(DictationState state)
    {
        _state = state;
        IsRecording = state.Status == DictationStatus.Recording;
        IsTranscribing = state.Status == DictationStatus.Transcribing;
        Status = state.Status switch
        {
            DictationStatus.Recording => "Listening…",
            DictationStatus.Transcribing => "Transcribing…",
            _ => state.Message ?? $"Hold {_hotKeyDisplay} to talk.",
        };
    }

    private void Show(Transcript transcript)
    {
        ResultText = transcript.Text;
        ResultDetails = string.Join(
            " · ",
            $"{transcript.Duration.TotalSeconds:F1} s",
            transcript.ModelName,
            $"transcribed in {transcript.ProcessingTime.TotalSeconds:F1} s");
    }

    private void OnUiThread(Action action)
    {
        if (_context is null)
        {
            action();
        }
        else
        {
            _context.Post(_ => action(), null);
        }
    }
}
