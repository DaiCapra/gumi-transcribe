using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumiTranscribe.Controllers;
using GumiTranscribe.Presentation.Languages;

namespace GumiTranscribe.Presentation.Models;

public sealed partial class ModelsViewModel : LoadableViewModel
{
    private readonly IModelsController _controller;
    private readonly IDictationController _dictation;
    private readonly SynchronizationContext? _context;
    private bool _refreshing;
    private bool _refreshAgain;
    private Dictionary<string, int> _catalogOrder = [];

    public ModelsViewModel(IModelsController controller, IDictationController dictation)
    {
        _controller = controller;
        _dictation = dictation;
        _context = SynchronizationContext.Current;

        _controller.Changed += OnChanged;
        _dictation.LoadingChanged += OnLoadingChanged;
        LanguagePicker.Picked += (_, name) => SelectedLanguage = name;
    }

    public ObservableCollection<ModelRowViewModel> Rows { get; } = [];

    protected override async Task LoadContentAsync() => Show(await _controller.GetModelsAsync());

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatches))]
    public partial string SearchText { get; set; } = "";

    public bool HasNoMatches => Rows.Count > 0 && Rows.All(row => !row.IsVisible);

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void ClearSearch() => SearchText = "";

    /// <summary>Filters the rows by language: all languages, then English, then the rest A to Z.</summary>
    public LanguagePickerViewModel LanguagePicker { get; } = new();

    /// <summary>Only models that transcribe this language are shown; null shows every model.</summary>
    [ObservableProperty]
    public partial string? SelectedLanguage { get; private set; }

    partial void OnSelectedLanguageChanged(string? value) => ApplyFilter();

    // Every language any model lists, keyed by name.
    private void CollectLanguages()
    {
        var names = Rows.SelectMany(row => row.LanguageNames).Distinct();
        var items = LanguageOrder.EnglishFirst(names)
            .Select(name => new LanguagePickerItem(name, name, DividerAfter: name == LanguageOrder.English))
            .Prepend(new LanguagePickerItem(null, "All languages"))
            .ToList();

        LanguagePicker.SetItems(items);
    }

    /// <summary>The column the rows are sorted by, or null for catalog order. Starts with ready-to-use models first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(StatusSortArrow), nameof(NameHeader), nameof(SizeHeader), nameof(SpeedHeader), nameof(AccuracyHeader))]
    public partial ModelSortColumn? SortColumn { get; private set; } = ModelSortColumn.Status;

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(StatusSortArrow), nameof(NameHeader), nameof(SizeHeader), nameof(SpeedHeader), nameof(AccuracyHeader))]
    public partial bool SortDescending { get; private set; } = true;

    /// <summary>The status column's header is an icon; this is the sort arrow beside it, or empty.</summary>
    public string StatusSortArrow => Header("", ModelSortColumn.Status).Trim();

    public string NameHeader => Header("NAME", ModelSortColumn.Name);

    public string SizeHeader => Header("SIZE", ModelSortColumn.Size);

    public string SpeedHeader => Header("SPEED", ModelSortColumn.Speed);

    public string AccuracyHeader => Header("EN", ModelSortColumn.Accuracy);

    // A new column starts with the best models first: ready to use, A to Z, smallest, fastest, most accurate.
    // Clicking the same column again reverses it.
    [RelayCommand]
    private void Sort(ModelSortColumn column)
    {
        if (SortColumn == column)
        {
            SortDescending = !SortDescending;
        }
        else
        {
            SortColumn = column;
            SortDescending = column is ModelSortColumn.Status or ModelSortColumn.Speed or ModelSortColumn.Accuracy;
        }

        ApplySort();
    }

    // Concurrent so one running download does not disable the other rows' buttons.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task Download(ModelRowViewModel row) => _controller.DownloadAsync(row.Id);

    [RelayCommand]
    private void Cancel(ModelRowViewModel row) => _controller.CancelDownload(row.Id);

    // The card click asks CanExecute first, so cards that cannot become active leave the click unhandled.
    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(CanSetActive))]
    private async Task SetActive(ModelRowViewModel row)
    {
        try
        {
            await _controller.SetActiveAsync(row.Id);
        }
        catch (InvalidOperationException)
        {
            // The model went away between rendering and the click; show its real state.
            await RefreshAsync();
        }
    }

    private static bool CanSetActive(ModelRowViewModel? row) => row?.CanSetActive == true;

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task Delete(ModelRowViewModel row) => _controller.DeleteAsync(row.Id);

    private void OnLoadingChanged()
    {
        if (_context is null || _context == SynchronizationContext.Current)
        {
            ShowLoading();
        }
        else
        {
            _context.Post(_ => ShowLoading(), null);
        }
    }

    private void ShowLoading()
    {
        var loading = _dictation.LoadingModelId;
        foreach (var row in Rows)
        {
            row.IsSwitching = row.Id == loading;
        }
    }

    // async void: an event handler. A failure reaches the app's UI-thread error handler.
    private async void OnChanged(object? sender, EventArgs e)
    {
        if (_context is null || _context == SynchronizationContext.Current)
        {
            await RefreshAsync();
        }
        else
        {
            _context.Post(async _ => await RefreshAsync(), null);
        }
    }

    // Changes arrive many times a second during a download. Only one fetch runs at a time;
    // changes that arrive meanwhile are folded into a single follow-up fetch.
    private async Task RefreshAsync()
    {
        if (_refreshing)
        {
            _refreshAgain = true;
            return;
        }

        _refreshing = true;

        try
        {
            do
            {
                _refreshAgain = false;
                Show(await _controller.GetModelsAsync());
            }
            while (_refreshAgain);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void Show(IReadOnlyList<ModelState> states)
    {
        _catalogOrder = states.Select((state, index) => (state.Id, index)).ToDictionary(p => p.Id, p => p.index);

        foreach (var state in states)
        {
            var row = Rows.FirstOrDefault(r => r.Id == state.Id);

            if (row is null)
            {
                Rows.Add(new ModelRowViewModel(state));
            }
            else
            {
                row.Update(state);
            }
        }

        ShowLoading();
        CollectLanguages();
        ApplySort();
        ApplyFilter();
    }

    // Sorts on top of catalog order, so ties keep their catalog places. Rows are moved, not
    // replaced, so their bindings and state survive.
    private void ApplySort()
    {
        var byCatalog = Rows.OrderBy(row => _catalogOrder.GetValueOrDefault(row.Id, int.MaxValue)).ToList();

        var sorted = SortColumn switch
        {
            ModelSortColumn.Status => Order(byCatalog, row => row.Status, Comparer<ModelStatus>.Default),
            ModelSortColumn.Name => Order(byCatalog, row => row.Name, StringComparer.CurrentCultureIgnoreCase),
            ModelSortColumn.Size => Order(byCatalog, row => row.SizeBytes, Comparer<long>.Default),
            ModelSortColumn.Speed => Order(byCatalog, row => row.SpeedScore, Comparer<int>.Default),
            ModelSortColumn.Accuracy => Order(byCatalog, row => row.AccuracyScore, Comparer<int>.Default),
            _ => byCatalog,
        };

        for (var i = 0; i < sorted.Count; i++)
        {
            var current = Rows.IndexOf(sorted[i]);

            if (current != i)
            {
                Rows.Move(current, i);
            }
        }
    }

    private List<ModelRowViewModel> Order<TKey>(
        List<ModelRowViewModel> rows,
        Func<ModelRowViewModel, TKey> key,
        IComparer<TKey> comparer) =>
        SortDescending
            ? rows.OrderByDescending(key, comparer).ToList()
            : rows.OrderBy(key, comparer).ToList();

    private string Header(string text, ModelSortColumn column) =>
        SortColumn != column ? text : SortDescending ? $"{text} ▼" : $"{text} ▲";

    // Names match fuzzily; descriptions only as plain text, or nearly any letters would match them.
    private void ApplyFilter()
    {
        foreach (var row in Rows)
        {
            var matchesText = FuzzyMatch.Matches(SearchText, row.Name)
                || row.Description.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
            var matchesLanguage = SelectedLanguage is null || row.LanguageNames.Contains(SelectedLanguage);

            row.IsVisible = matchesText && matchesLanguage;
        }

        OnPropertyChanged(nameof(HasNoMatches));
    }
}
