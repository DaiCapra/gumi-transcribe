using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ParrotStt.Controllers;

namespace ParrotStt.Presentation.Models;

public sealed partial class ModelsViewModel : LoadableViewModel
{
    private readonly IModelsController _controller;
    private readonly SynchronizationContext? _context;
    private bool _refreshing;
    private bool _refreshAgain;

    public ModelsViewModel(IModelsController controller)
    {
        _controller = controller;
        _context = SynchronizationContext.Current;

        _controller.Changed += OnChanged;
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

    // Concurrent so one running download does not disable the other rows' buttons.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task Download(ModelRowViewModel row) => _controller.DownloadAsync(row.Id);

    [RelayCommand]
    private void Cancel(ModelRowViewModel row) => _controller.CancelDownload(row.Id);

    [RelayCommand(AllowConcurrentExecutions = true)]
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

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task Delete(ModelRowViewModel row) => _controller.DeleteAsync(row.Id);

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

        ApplyFilter();
    }

    // Names match fuzzily; descriptions only as plain text, or nearly any letters would match them.
    private void ApplyFilter()
    {
        foreach (var row in Rows)
        {
            row.IsVisible = FuzzyMatch.Matches(SearchText, row.Name)
                || row.Description.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        OnPropertyChanged(nameof(HasNoMatches));
    }
}
