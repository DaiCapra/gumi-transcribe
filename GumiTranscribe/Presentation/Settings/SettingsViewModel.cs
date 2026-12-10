using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumiTranscribe.Controllers;
using GumiTranscribe.Presentation.Languages;

namespace GumiTranscribe.Presentation.Settings;

public sealed partial class SettingsViewModel : LoadableViewModel
{
    private readonly ISettingsController _controller;

    public SettingsViewModel(ISettingsController controller)
    {
        _controller = controller;

        _controller.LanguagesChanged += OnLanguagesChanged;
        LanguagePicker.Picked += OnLanguagePicked;
    }

    [ObservableProperty]
    public partial string DataFolder { get; private set; } = "";

    /// <summary>Auto first, then the active model's languages, keyed by code. Saved as soon as one is picked.</summary>
    public LanguagePickerViewModel LanguagePicker { get; } = new();

    /// <summary>Saved as soon as it changes.</summary>
    [ObservableProperty]
    public partial bool UseGpu { get; set; }

    /// <summary>Saved as soon as it changes.</summary>
    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    public IReadOnlyList<MinimizeOption> MinimizeOptions { get; } =
        [new(ToTray: false, "Taskbar"), new(ToTray: true, "System tray")];

    /// <summary>Saved as soon as it changes.</summary>
    [ObservableProperty]
    public partial bool MinimizeToTray { get; set; }

    public IReadOnlyList<StartupOption> StartupOptions { get; } =
        [new(Minimized: false, "Normal"), new(Minimized: true, "Minimized")];

    /// <summary>Saved as soon as it changes.</summary>
    [ObservableProperty]
    public partial bool StartMinimized { get; set; }

    protected override async Task LoadContentAsync()
    {
        var state = await _controller.GetSettingsAsync();

        Show(state);
        DataFolder = state.DataFolder;
    }

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    private async void OnLanguagePicked(object? sender, string? code) => await _controller.SetLanguageAsync(code);

    async partial void OnUseGpuChanged(bool value) => await SaveUnlessShowingAsync(() => _controller.SetUseGpuAsync(value));

    async partial void OnStartWithWindowsChanged(bool value) => await SaveUnlessShowingAsync(() => _controller.SetStartWithWindowsAsync(value));

    async partial void OnMinimizeToTrayChanged(bool value) => await SaveUnlessShowingAsync(() => _controller.SetMinimizeToTrayAsync(value));

    async partial void OnStartMinimizedChanged(bool value) => await SaveUnlessShowingAsync(() => _controller.SetStartMinimizedAsync(value));

    [RelayCommand]
    private Task OpenDataFolder() => _controller.OpenDataFolderAsync();

    /// <summary>
    /// A language the new model doesn't list shows as Auto but stays saved, so switching back to a
    /// model that has it picks it up again.
    /// </summary>
    private void Show(SettingsState state)
    {
        ShowSaved(() =>
        {
            LanguagePicker.SetItems(state.Languages.Select(option => LanguagePickerItem.Language(option.Code, option.Name)).ToList());
            LanguagePicker.Select(state.Languages.Any(option => option.Code == state.Language) ? state.Language : null);
            UseGpu = state.UseGpu;
            StartWithWindows = state.StartWithWindows;
            MinimizeToTray = state.MinimizeToTray;
            StartMinimized = state.StartMinimized;
        });
    }

    private void OnLanguagesChanged(object? sender, EventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        OnUiThread(() => _ = RefreshAsync());
    }

    private async Task RefreshAsync() => Show(await _controller.GetSettingsAsync());
}
