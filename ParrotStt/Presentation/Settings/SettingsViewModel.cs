using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ParrotStt.Controllers;

namespace ParrotStt.Presentation.Settings;

public sealed partial class SettingsViewModel : LoadableViewModel
{
    private readonly ISettingsController _controller;
    private string _defaultRepository = "";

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
        ModelRepository = state.ModelRepository;
        DataFolder = state.DataFolder;
    }

    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    partial void OnModelRepositoryChanged(string value)
    {
        Message = null;
        Error = null;
    }

    [RelayCommand]
    private async Task Save()
    {
        if (await _controller.TrySetModelRepositoryAsync(ModelRepository))
        {
            ModelRepository = (await _controller.GetSettingsAsync()).ModelRepository;
            Message = "Saved.";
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
