using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumiTranscribe.Controllers;
using GumiTranscribe.Presentation.Languages;

namespace GumiTranscribe.Presentation.Settings;

public sealed partial class SettingsViewModel : LoadableViewModel
{
    private readonly ISettingsController _controller;
    private readonly SynchronizationContext? _context;

    // Set while values come from the controller, so showing them doesn't save them back.
    private bool _showing;

    public SettingsViewModel(ISettingsController controller)
    {
        _controller = controller;
        _context = SynchronizationContext.Current;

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

    protected override async Task LoadContentAsync()
    {
        var state = await _controller.GetSettingsAsync();

        Show(state);
        DataFolder = state.DataFolder;
    }

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    private async void OnLanguagePicked(object? sender, string? code) => await _controller.SetLanguageAsync(code);

    async partial void OnUseGpuChanged(bool value)
    {
        if (!_showing)
        {
            await _controller.SetUseGpuAsync(value);
        }
    }

    async partial void OnStartWithWindowsChanged(bool value)
    {
        if (!_showing)
        {
            await _controller.SetStartWithWindowsAsync(value);
        }
    }

    async partial void OnMinimizeToTrayChanged(bool value)
    {
        if (!_showing)
        {
            await _controller.SetMinimizeToTrayAsync(value);
        }
    }

    [RelayCommand]
    private Task OpenDataFolder() => _controller.OpenDataFolderAsync();

    /// <summary>
    /// A language the new model doesn't list shows as Auto but stays saved, so switching back to a
    /// model that has it picks it up again.
    /// </summary>
    private void Show(SettingsState state)
    {
        _showing = true;

        try
        {
            LanguagePicker.SetItems(state.Languages.Select(option => new LanguagePickerItem(option.Code, option.Name, DividerAfter: option.Name == LanguageOrder.English)).ToList());
            LanguagePicker.Select(state.Languages.Any(option => option.Code == state.Language) ? state.Language : null);
            UseGpu = state.UseGpu;
            StartWithWindows = state.StartWithWindows;
            MinimizeToTray = state.MinimizeToTray;
        }
        finally
        {
            _showing = false;
        }
    }

    private void OnLanguagesChanged(object? sender, EventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        void Refresh() => _ = RefreshAsync();

        if (_context is null || _context == SynchronizationContext.Current)
        {
            Refresh();
        }
        else
        {
            _context.Post(_ => Refresh(), null);
        }
    }

    private async Task RefreshAsync() => Show(await _controller.GetSettingsAsync());
}
