using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ParrotStt.Controllers;

namespace ParrotStt.Presentation.Settings;

public sealed partial class SettingsViewModel : LoadableViewModel
{
    private readonly ISettingsController _controller;
    private string _defaultRepository = "";
    private string _savedRepository = "";

    public SettingsViewModel(ISettingsController controller)
    {
        _controller = controller;
    }

    [ObservableProperty]
    public partial string DataFolder { get; private set; } = "";

    [ObservableProperty]
    public partial string ModelRepository { get; set; } = "";

    protected override async Task LoadContentAsync()
    {
        var state = await _controller.GetSettingsAsync();

        _defaultRepository = state.DefaultModelRepository;
        _savedRepository = state.ModelRepository;
        ModelRepository = state.ModelRepository;
        DataFolder = state.DataFolder;
    }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    partial void OnModelRepositoryChanged(string value) => Error = null;

    /// <summary>Saves the repository if it changed. Runs on Enter and when the box loses focus.</summary>
    [RelayCommand]
    private async Task Save()
    {
        if (ModelRepository.Trim() == _savedRepository)
        {
            return;
        }

        if (await _controller.TrySetModelRepositoryAsync(ModelRepository))
        {
            _savedRepository = (await _controller.GetSettingsAsync()).ModelRepository;
            ModelRepository = _savedRepository;
        }
        else
        {
            Error = "Enter the repository as owner/name, for example " + _defaultRepository + ".";
        }
    }

    [RelayCommand]
    private Task OpenDataFolder() => _controller.OpenDataFolderAsync();

    [RelayCommand]
    private Task Reset()
    {
        ModelRepository = _defaultRepository;

        return Save();
    }
}
