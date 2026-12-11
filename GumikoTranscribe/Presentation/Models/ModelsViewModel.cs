using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation.Languages;

namespace GumikoTranscribe.Presentation.Models;

public sealed partial class ModelsViewModel : LoadableViewModel
{
    private readonly IModelsController _controller;
    private readonly IDictationController _dictation;
    private readonly Coalescer _refresh;
    private Dictionary<string, int> _catalogOrder = [];

    public ModelsViewModel(IModelsController controller, IDictationController dictation)
    {
        _controller = controller;
        _dictation = dictation;
        _refresh = new(async () => Show(await _controller.GetModelsAsync()));

        // async lambda: a failed refresh reaches the app's UI-thread error handler.
        _controller.Changed += (_, _) => OnUiThread(async () => await RefreshAsync());
        _dictation.LoadingChanged += () => OnUiThread(ShowLoading);
        LanguagePicker.Picked += (_, code) => SelectedLanguage = code;
        Translator.Instance.LanguageChanged += (_, _) => ShowText();
    }

    public ObservableCollection<ModelRowViewModel> Rows { get; } = [];

    protected override async Task LoadContentAsync()
    {
        var filters = await _controller.GetFiltersAsync();
        var sort = await _controller.GetSortAsync();

        SortColumn = sort.Column;
        SortDescending = sort.Descending;
        Show(await _controller.GetModelsAsync());

        // A language no model lists anymore would hide every row, so it falls back to all languages.
        var language = Rows.Any(row => row.LanguageCodes.Contains(filters.Language)) ? filters.Language : null;

        ShowSaved(() =>
        {
            LanguagePicker.Select(language);
            SelectedLanguage = language;
            Hardware = filters.Hardware;
        });
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatches))]
    public partial string SearchText { get; set; } = "";

    public bool HasNoMatches => Rows.Count > 0 && Rows.All(row => !row.IsVisible);

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void ClearSearch() => SearchText = "";

    /// <summary>Filters the rows by language: all languages, then English, then the rest A to Z.</summary>
    public LanguagePickerViewModel LanguagePicker { get; } = new();

    /// <summary>Only models that transcribe this language, by code, are shown; null shows every model.</summary>
    [ObservableProperty]
    public partial string? SelectedLanguage { get; private set; }

    partial void OnSelectedLanguageChanged(string? value) => FilterAndSave();

    /// <summary>Filters the rows by whether they have run on the GPU.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<HardwareOption> HardwareOptions { get; private set; } = HardwareChoices();

    [ObservableProperty]
    public partial HardwareFilter Hardware { get; set; } = HardwareFilter.All;

    partial void OnHardwareChanged(HardwareFilter value) => FilterAndSave();

    private void FilterAndSave()
    {
        ApplyFilter();
        Save(() => _controller.SetFiltersAsync(new ModelFilters(SelectedLanguage, Hardware)));
    }

    private static IReadOnlyList<HardwareOption> HardwareChoices() =>
    [
        new(HardwareFilter.All, Strings.Models_AllHardware),
        new(HardwareFilter.Gpu, "GPU"),
        new(HardwareFilter.CpuOnly, Strings.Models_CpuOnly),
    ];

    // Builds the text made here again, in the display language just chosen.
    private void ShowText()
    {
        HardwareOptions = HardwareChoices();

        // A new list clears the drop-down's choice; show the filter again.
        OnPropertyChanged(nameof(Hardware));
        ShowHeaders();
        CollectLanguages();

        foreach (var row in Rows)
        {
            row.ShowText();
        }
    }

    // Every language any model lists, keyed by code, each in its own name but ordered by English name.
    private void CollectLanguages()
    {
        var codes = Rows.SelectMany(row => row.LanguageCodes).Distinct();
        var items = LanguageOrder.EnglishFirst(codes, LanguageName.Of)
            .Select(code => LanguagePickerItem.Language(code, LanguageName.NativeOf(code), LanguageName.Of(code)))
            .Prepend(new LanguagePickerItem(null, Strings.Models_AllLanguages))
            .ToList();

        LanguagePicker.SetItems(items);
    }

    /// <summary>The column the rows are sorted by: the last one chosen, or ready-to-use models first.</summary>
    [ObservableProperty]
    public partial ModelSortColumn SortColumn { get; private set; } = ModelSortColumn.Status;

    [ObservableProperty]
    public partial bool SortDescending { get; private set; } = true;

    partial void OnSortColumnChanged(ModelSortColumn value) => ShowHeaders();

    partial void OnSortDescendingChanged(bool value) => ShowHeaders();

    /// <summary>The status column's header is an icon; this is the sort arrow beside it, or empty.</summary>
    public string StatusSortArrow => Header("", ModelSortColumn.Status).Trim();

    /// <summary>The favorite column's header is a star; this is the sort arrow beside it, or empty.</summary>
    public string FavoriteSortArrow => Header("", ModelSortColumn.Favorite).Trim();

    public string NameHeader => Header(Strings.Models_Header_Name, ModelSortColumn.Name);

    public string SizeHeader => Header(Strings.Models_Header_Size, ModelSortColumn.Size);

    public string SpeedHeader => Header(Strings.Models_Header_Speed, ModelSortColumn.Speed);

    public string AccuracyHeader => Header(Strings.Models_Header_Accuracy, ModelSortColumn.Accuracy);

    private void ShowHeaders()
    {
        OnPropertyChanged(nameof(StatusSortArrow));
        OnPropertyChanged(nameof(FavoriteSortArrow));
        OnPropertyChanged(nameof(NameHeader));
        OnPropertyChanged(nameof(SizeHeader));
        OnPropertyChanged(nameof(SpeedHeader));
        OnPropertyChanged(nameof(AccuracyHeader));
    }

    // A new column starts with the best models first: ready to use, favorites, A to Z, smallest, fastest, most accurate.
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
            SortDescending = column is ModelSortColumn.Status or ModelSortColumn.Favorite or ModelSortColumn.Speed
                or ModelSortColumn.Accuracy;
        }

        ApplySort();
        Save(() => _controller.SetSortAsync(new ModelSort(SortColumn, SortDescending)));
    }

    // Concurrent so one running download does not disable the other rows' buttons.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task Download(ModelRowViewModel row) => _controller.DownloadAsync(row.Id);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ToggleFavorite(ModelRowViewModel row) => _controller.SetFavoriteAsync(row.Id, !row.IsFavorite);

    [RelayCommand]
    private void Pause(ModelRowViewModel row) => _controller.CancelDownload(row.Id);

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

    // Clicking a row downloads a model that is not on disk yet and makes a downloaded one active.
    // The click asks CanExecute first, so rows that do neither leave the click to window drag.
    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(CanClickRow))]
    private Task ClickRow(ModelRowViewModel row) => row.CanDownload ? Download(row) : SetActive(row);

    private static bool CanClickRow(ModelRowViewModel? row) => row?.IsClickable == true;

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task Delete(ModelRowViewModel row) => _controller.DeleteAsync(row.Id);

    private void ShowLoading()
    {
        var loading = _dictation.LoadingModelId;
        foreach (var row in Rows)
        {
            row.IsSwitching = row.Id == loading;
        }
    }

    // Changes arrive many times a second during a download, so they are folded into as few fetches as can be.
    private Task RefreshAsync() => _refresh.RunAsync();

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
            ModelSortColumn.Favorite => Order(byCatalog, row => row.IsFavorite),
            ModelSortColumn.Name => Order(byCatalog, row => row.Name, StringComparer.CurrentCultureIgnoreCase),
            ModelSortColumn.Size => Order(byCatalog, row => row.SizeBytes),
            ModelSortColumn.Speed => Order(byCatalog, row => row.SpeedScore),
            ModelSortColumn.Accuracy => Order(byCatalog, row => row.AccuracyScore),
            _ => Order(byCatalog, row => row.Status),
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
        IComparer<TKey>? comparer = null) =>
        SortDescending
            ? rows.OrderByDescending(key, comparer).ToList()
            : rows.OrderBy(key, comparer).ToList();

    private string Header(string text, ModelSortColumn column) =>
        SortColumn != column ? text : SortDescending ? $"{text} ▼" : $"{text} ▲";

    private void ApplyFilter()
    {
        foreach (var row in Rows)
        {
            row.IsVisible = row.Matches(SearchText, SelectedLanguage, Hardware);
        }

        OnPropertyChanged(nameof(HasNoMatches));
    }
}
