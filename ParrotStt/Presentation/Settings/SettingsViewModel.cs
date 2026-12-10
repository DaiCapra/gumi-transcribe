using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ParrotStt.Controllers;

namespace ParrotStt.Presentation.Settings;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsController _controller;
    private readonly string _defaultRepository;

    public SettingsViewModel(ISettingsController controller)
    {
        _controller = controller;

        var state = controller.GetSettings();
        _defaultRepository = state.DefaultModelRepository;
        ModelRepository = state.ModelRepository;
        DataFolder = state.DataFolder;
    }

    public string DataFolder { get; }

    [ObservableProperty]
    public partial string ModelRepository { get; set; }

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
    private void Save()
    {
        if (_controller.TrySetModelRepository(ModelRepository))
        {
            ModelRepository = _controller.GetSettings().ModelRepository;
            Message = "Saved.";
        }
        else
        {
            Error = "Enter the repository as owner/name, for example " + _defaultRepository + ".";
        }
    }

    [RelayCommand]
    private void OpenDataFolder() => _controller.OpenDataFolder();

    [RelayCommand]
    private void Reset()
    {
        ModelRepository = _defaultRepository;
        Save();
    }
}
