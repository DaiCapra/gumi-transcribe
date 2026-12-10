using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumiTranscribe.Controllers;

namespace GumiTranscribe.Presentation.History;

/// <summary>
/// Shows what the dictation is doing, the latest transcript and, when history is on, the saved ones.
/// The latest transcript is shown either way; it is only written to disk by the history.
/// </summary>
public sealed partial class HistoryViewModel : LoadableViewModel
{
    private readonly IDictationController _dictation;
    private readonly IHistoryController _history;
    private readonly SynchronizationContext? _context;
    private DictationState _state;

    // Set while the saved setting is shown, so showing it doesn't save it back.
    private bool _showingHistory;

    public HistoryViewModel(IDictationController dictation, IHistoryController history)
    {
        _dictation = dictation;
        _history = history;
        _context = SynchronizationContext.Current;
        _state = dictation.State;

        _dictation.StateChanged += state => OnUiThread(() => Show(state));
        _dictation.Transcribed += transcript => OnUiThread(() => Show(transcript));
        _history.Changed += () => OnUiThread(() => _ = RefreshHistoryAsync());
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

    /// <summary>Save each transcript to the data folder. Saved as soon as it changes.</summary>
    [ObservableProperty]
    public partial bool SaveHistory { get; set; }

    /// <summary>The saved transcripts, newest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems), nameof(CanClear))]
    public partial IReadOnlyList<HistoryItemViewModel> Items { get; private set; } = [];

    public bool HasItems => Items.Count > 0;

    /// <summary>Clear history was clicked and waits for Delete or Cancel.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanClear))]
    public partial bool IsConfirmingClear { get; private set; }

    public bool CanClear => HasItems && !IsConfirmingClear;

    protected override async Task LoadContentAsync()
    {
        Show(_state);
        await RefreshHistoryAsync();
    }

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    async partial void OnSaveHistoryChanged(bool value)
    {
        if (!_showingHistory)
        {
            await _history.SetEnabledAsync(value);
        }
    }

    [RelayCommand]
    private static void CopyItem(HistoryItemViewModel item) => Clipboard.SetText(item.Text);

    [RelayCommand]
    private Task DeleteItem(HistoryItemViewModel item) => _history.DeleteAsync(item.Id);

    [RelayCommand]
    private void Clear() => IsConfirmingClear = true;

    [RelayCommand]
    private void CancelClear() => IsConfirmingClear = false;

    [RelayCommand]
    private Task ConfirmClear()
    {
        IsConfirmingClear = false;
        return _history.ClearAsync();
    }

    private async Task RefreshHistoryAsync()
    {
        var state = await _history.GetAsync();

        _showingHistory = true;
        SaveHistory = state.Enabled;
        _showingHistory = false;

        Items = state.Items
            .Select(item => new HistoryItemViewModel(
                item.Id,
                item.Transcript.Text,
                string.Join(
                    " · ",
                    item.Transcript.RecordedAt.LocalDateTime.ToString("g"),
                    $"{item.Transcript.Duration.TotalSeconds:F1} s",
                    item.Transcript.ModelName)))
            .ToList();

        if (!HasItems)
        {
            IsConfirmingClear = false;
        }
    }

    /// <summary>The hold-to-talk button went down. Does the same as pressing the hotkey.</summary>
    public Task PressAsync() => _dictation.PressAsync();

    public Task ReleaseAsync() => _dictation.ReleaseAsync();

    [RelayCommand(CanExecute = nameof(HasResult))]
    private void Copy() => Clipboard.SetText(ResultText!);

    private void Show(DictationState state)
    {
        _state = state;
        IsRecording = state.Status == DictationStatus.Recording;
        IsTranscribing = state.Status == DictationStatus.Transcribing;
        Status = state.Status switch
        {
            DictationStatus.Recording => "Listening…",
            DictationStatus.Transcribing => "Transcribing…",
            _ => state.Message ?? "",
        };
    }

    private void Show(Transcript transcript)
    {
        ResultText = transcript.Text;
        ResultDetails = string.Join(
            " · ",
            $"{transcript.Duration.TotalSeconds:F1} s",
            transcript.ModelName,
            transcript.UsedGpu ? "GPU" : "CPU",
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
