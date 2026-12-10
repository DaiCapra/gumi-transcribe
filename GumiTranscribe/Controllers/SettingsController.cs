using System.ComponentModel;
using System.Globalization;
using System.IO;
using GumiTranscribe.Data;

namespace GumiTranscribe.Controllers;

public sealed class SettingsController : ISettingsController
{
    private readonly ISettingsStore _settings;
    private readonly IModelCatalog _catalog;
    private readonly AppPaths _paths;
    private readonly IFolderOpener _folders;
    private readonly IStartupRegistration _startup;
    private readonly IAppLog _log;
    private readonly object _lock = new();
    private string? _activeModelId;

    public SettingsController(
        ISettingsStore settings,
        IModelCatalog catalog,
        AppPaths paths,
        IFolderOpener folders,
        IStartupRegistration startup,
        IAppLog log)
    {
        _settings = settings;
        _catalog = catalog;
        _paths = paths;
        _folders = folders;
        _startup = startup;
        _log = log;

        var current = settings.Load();
        _activeModelId = current.ActiveModelId;
        MinimizeToTray = current.MinimizeToTray;
        StartMinimized = current.StartMinimized;
        _settings.Changed += OnSettingsChanged;
    }

    public event EventHandler? LanguagesChanged;

    public bool MinimizeToTray { get; private set; }

    public bool StartMinimized { get; private set; }

    public Task<SettingsState> GetSettingsAsync() => Task.Run(() =>
    {
        var current = _settings.Load();

        return new SettingsState(
            current.Language,
            Languages(current.ActiveModelId),
            _paths.Root,
            current.UseGpu,
            _startup.IsEnabled,
            current.MinimizeToTray,
            current.StartMinimized);
    });

    public Task SetLanguageAsync(string? code) => SaveAsync(
        current => current with { Language = code },
        $"Language set to {(code is null ? "automatic" : LanguageName.Of(code))}");

    public Task SetUseGpuAsync(bool useGpu) => SaveAsync(
        current => current with { UseGpu = useGpu },
        useGpu ? "Using the GPU when there is one" : "Using the CPU");

    public Task SetStartWithWindowsAsync(bool enabled) => Task.Run(() =>
    {
        try
        {
            _startup.SetEnabled(enabled);
            _log.Write(enabled ? "Starting with Windows" : "Not starting with Windows");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            _log.Write($"Could not change starting with Windows: {ex.Message}");
        }
    });

    public Task SetMinimizeToTrayAsync(bool toTray) => SaveAsync(
        current => current with { MinimizeToTray = toTray },
        toTray ? "Minimizing to the system tray" : "Minimizing to the taskbar");

    public Task SetStartMinimizedAsync(bool minimized) => SaveAsync(
        current => current with { StartMinimized = minimized },
        minimized ? "Starting minimized" : "Starting with the window open");

    public Task OpenDataFolderAsync() => Task.Run(() =>
    {
        try
        {
            _folders.Open(_paths.Root);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            _log.Write($"Could not open the data folder: {ex.Message}");
        }
    });

    /// <summary>
    /// Auto first, then English, then the active model's other languages by name. With no active model, every language in
    /// the catalog, so the choice is ready before the first download.
    /// </summary>
    private IReadOnlyList<LanguageOption> Languages(string? activeModelId)
    {
        var active = _catalog.Find(activeModelId);
        var codes = active?.Languages ?? _catalog.Models.SelectMany(model => model.Languages).Distinct().ToList();
        var automatic = active is { DetectsLanguage: false } ? "Auto (English)" : "Auto";

        return LanguageOrder.EnglishFirst(codes.Select(code => new LanguageOption(code, LanguageName.Of(code))), option => option.Name)
            .Prepend(new LanguageOption(null, automatic))
            .ToList();
    }

    private Task SaveAsync(Func<AppSettings, AppSettings> change, string message) => Task.Run(() =>
    {
        _settings.Update(change);
        _log.Write(message);
    });

    private void OnSettingsChanged(AppSettings settings)
    {
        MinimizeToTray = settings.MinimizeToTray;
        StartMinimized = settings.StartMinimized;

        lock (_lock)
        {
            if (settings.ActiveModelId == _activeModelId)
            {
                return;
            }

            _activeModelId = settings.ActiveModelId;
        }

        LanguagesChanged?.Invoke(this, EventArgs.Empty);
    }
}
