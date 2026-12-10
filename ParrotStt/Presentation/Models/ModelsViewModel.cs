using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ParrotStt.Controllers;

namespace ParrotStt.Presentation.Models;

public sealed partial class ModelsViewModel : ObservableObject
{
    private readonly IModelsController _controller;
    private readonly SynchronizationContext? _context;

    public ModelsViewModel(IModelsController controller)
    {
        _controller = controller;
        _context = SynchronizationContext.Current;

        Rows = new ObservableCollection<ModelRowViewModel>(
            controller.GetModels().Select(state => new ModelRowViewModel(state)));

        _controller.Changed += OnChanged;
    }

    public ObservableCollection<ModelRowViewModel> Rows { get; }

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

    [RelayCommand]
    private void SetActive(ModelRowViewModel row)
    {
        try
        {
            _controller.SetActive(row.Id);
        }
        catch (InvalidOperationException)
        {
            // The model went away between rendering and the click; show its real state.
            Refresh();
        }
    }

    [RelayCommand]
    private void Delete(ModelRowViewModel row) => _controller.Delete(row.Id);

    private void OnChanged(object? sender, EventArgs e)
    {
        if (_context is null || _context == SynchronizationContext.Current)
        {
            Refresh();
        }
        else
        {
            _context.Post(_ => Refresh(), null);
        }
    }

    private void Refresh()
    {
        foreach (var state in _controller.GetModels())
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
