using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.History;

/// <summary>
/// Shows what the dictation is doing, the latest transcript and, when history is on, the saved ones.
/// The latest transcript is shown either way; it is only written to disk by the history.
/// </summary>
public sealed partial class HistoryViewModel : LoadableViewModel
{
    private readonly IDictationController _dictation;
    private readonly IHistoryController _history;
    private readonly IWordsController _words;
    private DictationState _state;
    private Transcript? _transcript;

    // Every saved transcript, newest first; Items shows those matching the search.
    private IReadOnlyList<HistoryItemViewModel> _allItems = [];
    private bool _loaded;

    public HistoryViewModel(IDictationController dictation, IHistoryController history, IWordsController words)
    {
        _dictation = dictation;
        _history = history;
        _words = words;
        _state = dictation.State;

        _dictation.StateChanged += state => OnUiThread(() => Show(state));
        _dictation.Transcribed += transcript => OnUiThread(() => Show(transcript));
        _history.Changed += () => OnUiThread(() => _ = RefreshHistoryAsync());
        Translator.Instance.LanguageChanged += (_, _) =>
        {
            ShowText();
            ShowSaved(() =>
            {
                LimitOptions = LimitChoices(HistoryLimit);
                OnPropertyChanged(nameof(HistoryLimit));
            });
        };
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

    /// <summary>How many transcripts to keep; 0 keeps them all. Saved as soon as it changes.</summary>
    [ObservableProperty]
    public partial int HistoryLimit { get; set; }

    /// <summary>The sizes to pick from, plus the saved one if it is not among them.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<HistoryLimitOption> LimitOptions { get; private set; } = LimitChoices(0);

    /// <summary>The saved transcripts that match the search, newest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatches))]
    public partial IReadOnlyList<HistoryItemViewModel> Items { get; private set; } = [];

    public bool HasItems => _allItems.Count > 0;

    /// <summary>Fuzzy-matched against each transcript's words.</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    public bool HasNoMatches => HasItems && Items.Count == 0;

    protected override async Task LoadContentAsync()
    {
        Show(_state);
        await RefreshHistoryAsync();
    }

    partial void OnSaveHistoryChanged(bool value) => Save(() => _history.SetEnabledAsync(value));

    partial void OnHistoryLimitChanged(int value) => Save(() => _history.SetLimitAsync(value));

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void ClearSearch() => SearchText = "";

    [RelayCommand(CanExecute = nameof(HasResult))]
    private void Copy() => Clipboard.SetText(ResultText!);

    [RelayCommand]
    private static void CopyItem(HistoryItemViewModel item) => Clipboard.SetText(item.Text);

    /// <summary>Adds a transcript to the corrected sentences on the Words tab, to fix there.</summary>
    [RelayCommand]
    private Task AddCorrection(string? text) => text is null ? Task.CompletedTask : _words.AddCorrectionAsync(text);

    [RelayCommand]
    private Task DeleteItem(HistoryItemViewModel item) => _history.DeleteAsync(item.Id);

    [RelayCommand]
    private Task Clear() => _history.ClearAsync();

    private async Task RefreshHistoryAsync()
    {
        var state = await _history.GetAsync();

        ShowSaved(() =>
        {
            SaveHistory = state.Enabled;
            if (LimitOptions.All(option => option.Value != state.Limit))
            {
                LimitOptions = LimitChoices(state.Limit);
            }

            HistoryLimit = state.Limit;
        });

        // Nothing is new on the first load: those were all saved before.
        var known = _allItems.Select(item => item.Id).ToHashSet();

        _allItems = state.Items
            .Select(item => new HistoryItemViewModel(
                item.Id,
                item.Transcript.Text,
                Details(
                    item.Transcript.RecordedAt.LocalDateTime.ToString("g"),
                    $"{item.Transcript.Duration.TotalSeconds:F1} s",
                    item.Transcript.ModelName),
                IsNew: _loaded && !known.Contains(item.Id)))
            .ToList();
        _loaded = true;
        ApplyFilter();
        OnPropertyChanged(nameof(HasItems));
    }

    private void ApplyFilter() =>
        Items = _allItems.Where(item => FuzzyMatch.MatchesWords(SearchText, item.Text)).ToList();

    private void Show(DictationState state)
    {
        _state = state;
        IsRecording = state.Status == DictationStatus.Recording;
        IsTranscribing = state.Status == DictationStatus.Transcribing;
        Status = state.Status switch
        {
            DictationStatus.Recording => Strings.Status_Listening,
            DictationStatus.Transcribing => Strings.Status_Transcribing,
            _ => state.Message ?? "",
        };
    }

    // Shows the status and the latest transcript's details again, in the display language just chosen.
    private void ShowText()
    {
        Show(_state);

        if (_transcript is not null)
        {
            Show(_transcript);
        }
    }

    private void Show(Transcript transcript)
    {
        _transcript = transcript;
        ResultText = transcript.Text;
        ResultDetails = Details(
            $"{transcript.Duration.TotalSeconds:F1} s",
            transcript.ModelName,
            transcript.UsedGpu ? "GPU" : "CPU",
            string.Format(Strings.History_TranscribedIn, transcript.ProcessingTime.TotalSeconds));
    }

    private static readonly int[] Limits = [100, 500, 1000, 10000];

    private static IReadOnlyList<HistoryLimitOption> LimitChoices(int saved) =>
        Limits.Append(saved)
            .Where(limit => limit > 0)
            .Distinct()
            .Order()
            .Select(limit => new HistoryLimitOption(limit, string.Format(Strings.History_KeepLastN, limit.ToString("N0"))))
            .Append(new HistoryLimitOption(0, Strings.History_KeepAll))
            .ToList();

    private static string Details(params string[] parts) => string.Join(" · ", parts);
}
