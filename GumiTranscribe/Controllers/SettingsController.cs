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
        _settings.Changed += OnSettingsChanged;
    }

    public event EventHandler? LanguagesChanged;

    public bool MinimizeToTray { get; private set; }

    public Task<SettingsState> GetSettingsAsync() => Task.Run(() =>
    {
        var current = _settings.Load();

        return new SettingsState(
            current.Language,
            Languages(current.ActiveModelId),
            _paths.Root,
            current.UseGpu,
            _startup.IsEnabled,
            current.MinimizeToTray);
    });

    public Task SetLanguageAsync(string? code) => Task.Run(() =>
    {
        _settings.Update(current => current with { Language = code });
        _log.Write($"Language set to {(code is null ? "automatic" : LanguageName(code))}");
    });

    public Task SetUseGpuAsync(bool useGpu) => Task.Run(() =>
    {
        _settings.Update(current => current with { UseGpu = useGpu });
        _log.Write(useGpu ? "Using the GPU when there is one" : "Using the CPU");
    });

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

    public Task SetMinimizeToTrayAsync(bool toTray) => Task.Run(() =>
    {
        _settings.Update(current => current with { MinimizeToTray = toTray });
        _log.Write(toTray ? "Minimizing to the system tray" : "Minimizing to the taskbar");
    });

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

    /// <summary>"German" for "de". A code .NET doesn't know, such as Whisper's "jw", is shown as it is.</summary>
    public static string LanguageName(string code)
    {
        if (code == "jw")
        {
            return "Javanese";
        }

        try
        {
            var name = CultureInfo.GetCultureInfo(code).EnglishName;

            return name.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase) ? code : name;
        }
        catch (CultureNotFoundException)
        {
            return code;
        }
    }

    /// <summary>
    /// Auto first, then English, then the active model's other languages by name. With no active model, every language in
    /// the catalog, so the choice is ready before the first download.
    /// </summary>
    private IReadOnlyList<LanguageOption> Languages(string? activeModelId)
    {
        var models = _catalog.Models;
        var active = models.FirstOrDefault(model => model.Id == activeModelId);
        var codes = active?.Languages ?? models.SelectMany(model => model.Languages).Distinct().ToList();
        var automatic = active is { DetectsLanguage: false } ? "Auto (English)" : "Auto";

        return LanguageOrder.EnglishFirst(codes.Select(code => new LanguageOption(code, LanguageName(code))), option => option.Name)
            .Prepend(new LanguageOption(null, automatic))
            .ToList();
    }

    private void OnSettingsChanged(AppSettings settings)
    {
        MinimizeToTray = settings.MinimizeToTray;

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
