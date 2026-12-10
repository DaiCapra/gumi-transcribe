using CommunityToolkit.Mvvm.ComponentModel;
using GumiTranscribe.Controllers;

namespace GumiTranscribe.Presentation.Models;

/// <summary>The model in use, shown at the bottom of the sidebar, and whether it is still loading.</summary>
public sealed partial class ActiveModelViewModel : LoadableViewModel
{
    private readonly IModelsController _models;
    private readonly IDictationController _dictation;
    private readonly SynchronizationContext? _context;
    private string? _activeId;

    public ActiveModelViewModel(IModelsController models, IDictationController dictation)
    {
        _models = models;
        _dictation = dictation;
        _context = SynchronizationContext.Current;

        _models.Changed += (_, _) => OnUiThread(() => _ = RefreshAsync());
        _dictation.LoadingChanged += () => OnUiThread(ShowLoading);
    }

    /// <summary>The active model's name, or null when there is none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasModel), nameof(Text))]
    public partial string? Name { get; private set; }

    [ObservableProperty]
    public partial bool IsSwitching { get; private set; }

    public bool HasModel => Name is not null;

    public string Text => Name ?? "No model";

    protected override Task LoadContentAsync() => RefreshAsync();

    private async Task RefreshAsync()
    {
        var active = (await _models.GetModelsAsync()).FirstOrDefault(model => model.Status == ModelStatus.Active);

        _activeId = active?.Id;
        Name = active?.Name;
        ShowLoading();
    }

    private void ShowLoading()
    {
        var loading = _dictation.LoadingModelId;
        IsSwitching = loading is not null && loading == _activeId;
    }

    private void OnUiThread(Action action)
    {
        if (_context is null || _context == SynchronizationContext.Current)
        {
            action();
        }
        else
        {
            _context.Post(_ => action(), null);
        }
    }
}
