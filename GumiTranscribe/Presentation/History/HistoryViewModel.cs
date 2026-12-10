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
    private DictationState _state;

    public HistoryViewModel(IDictationController dictation, IHistoryController history)
    {
        _dictation = dictation;
        _history = history;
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

    // Every saved transcript, newest first; Items shows those matching the search.
    private IReadOnlyList<HistoryItemViewModel> _allItems = [];

    /// <summary>The saved transcripts that match the search, newest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatches))]
    public partial IReadOnlyList<HistoryItemViewModel> Items { get; private set; } = [];

    public bool HasItems => _allItems.Count > 0;

    /// <summary>Fuzzy-matched against each transcript's words.</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    public bool HasNoMatches => HasItems && Items.Count == 0;

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void ClearSearch() => SearchText = "";

    private void ApplyFilter() =>
        Items = _allItems.Where(item => FuzzyMatch.MatchesWords(SearchText, item.Text)).ToList();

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
    async partial void OnSaveHistoryChanged(bool value) => await SaveUnlessShowingAsync(() => _history.SetEnabledAsync(value));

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

        ShowSaved(() => SaveHistory = state.Enabled);

        _allItems = state.Items
            .Select(item => new HistoryItemViewModel(
                item.Id,
                item.Transcript.Text,
                Details(
                    item.Transcript.RecordedAt.LocalDateTime.ToString("g"),
                    $"{item.Transcript.Duration.TotalSeconds:F1} s",
                    item.Transcript.ModelName)))
            .ToList();
        ApplyFilter();
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(CanClear));

        if (!HasItems)
        {
            IsConfirmingClear = false;
        }
    }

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
        ResultDetails = Details(
            $"{transcript.Duration.TotalSeconds:F1} s",
            transcript.ModelName,
            transcript.UsedGpu ? "GPU" : "CPU",
            $"transcribed in {transcript.ProcessingTime.TotalSeconds:F1} s");
    }

    private static string Details(params string[] parts) => string.Join(" · ", parts);
}
