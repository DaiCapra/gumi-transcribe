using System.ComponentModel;
using System.Globalization;
using System.IO;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

public sealed class SettingsController : ISettingsController
{
    private readonly ISettingsStore _settings;
    private readonly IModelCatalog _catalog;
    private readonly AppPaths _paths;
    private readonly IFolderOpener _folders;
    private readonly IStartupRegistration _startup;
    private readonly IAudioDevices _microphones;
    private readonly IAppLog _log;
    private readonly object _lock = new();
    private string? _activeModelId;

    public SettingsController(
        ISettingsStore settings,
        IModelCatalog catalog,
        AppPaths paths,
        IFolderOpener folders,
        IStartupRegistration startup,
        IAudioDevices microphones,
        IAppLog log)
    {
        _settings = settings;
        _catalog = catalog;
        _paths = paths;
        _folders = folders;
        _startup = startup;
        _microphones = microphones;
        _log = log;

        var current = settings.Load();
        _activeModelId = current.ActiveModelId;
        MinimizeToTray = current.MinimizeToTray;
        StartMinimized = current.StartMinimized;
        CloseToTray = current.CloseToTray;
        CloseToTrayHintShown = current.CloseToTrayHintShown;
        Animations = current.Animations;
        _settings.Changed += OnSettingsChanged;
    }

    public event EventHandler? LanguagesChanged;

    public event EventHandler? DisplayLanguageChanged;

    public bool MinimizeToTray { get; private set; }

    public bool StartMinimized { get; private set; }

    public bool CloseToTray { get; private set; }

    public bool CloseToTrayHintShown { get; private set; }

    public bool Animations { get; private set; }

    public Task<SettingsState> GetSettingsAsync() => Task.Run(() =>
    {
        var current = _settings.Load();
        var active = _catalog.Find(current.ActiveModelId);

        return new SettingsState(
            active is null ? current.Language : DictationController.LanguageFor(active, current.Language),
            Languages(active),
            _paths.Root,
            current.UseGpu,
            _startup.IsEnabled,
            current.MinimizeToTray,
            current.StartMinimized,
            current.CloseToTray,
            current.PasteText,
            current.PasteWhereStarted,
            current.MicrophoneId,
            Microphones(current.MicrophoneId),
            current.SkipSilence,
            current.TranscribeWhileSpeaking,
            current.ShowTextWhileSpeaking,
            current.DisplayLanguage,
            DisplayLanguages(),
            current.Animations,
            current.KeepMicrophoneOpenSeconds);
    });

    public void ApplyDisplayLanguage() => UseDisplayLanguage(_settings.Load().DisplayLanguage);

    public async Task SetDisplayLanguageAsync(string? culture)
    {
        UseDisplayLanguage(culture);

        // Saved first, so a view that reads the settings again on the event sees the new choice.
        await SaveAsync(
            current => current with { DisplayLanguage = culture },
            $"App language set to {culture ?? "the Windows language"}");

        DisplayLanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public Task<IReadOnlyList<MicrophoneOption>> GetMicrophonesAsync() =>
        Task.Run(() => Microphones(_settings.Load().MicrophoneId));

    public Task SetMicrophoneAsync(string? id) => Task.Run(() =>
    {
        var name = id is null ? "the Windows default" : _microphones.List().FirstOrDefault(device => device.Id == id)?.Name ?? id;
        _settings.Update(current => current with { MicrophoneId = id });
        _log.Write($"Recording from {name}");
    });

    public Task SetKeepMicrophoneOpenAsync(int seconds) => SaveAsync(
        current => current with { KeepMicrophoneOpenSeconds = seconds },
        seconds > 0 ? $"Keeping the microphone open {seconds} s after recording" : "Closing the microphone after recording");

    public Task SetLanguageAsync(string? code) => SaveAsync(
        current => current with { Language = code },
        $"Language set to {(code is null ? "automatic" : LanguageName.Of(code))}");

    public Task SetUseGpuAsync(bool useGpu) => SaveAsync(
        current => current with { UseGpu = useGpu },
        useGpu ? "Using the GPU when there is one" : "Using the CPU");

    public Task SetSkipSilenceAsync(bool skip) => SaveAsync(
        current => current with { SkipSilence = skip },
        skip ? "Skipping silence" : "Not skipping silence");

    public Task SetTranscribeWhileSpeakingAsync(bool whileSpeaking) => SaveAsync(
        current => current with { TranscribeWhileSpeaking = whileSpeaking },
        whileSpeaking ? "Transcribing while speaking" : "Transcribing after recording");

    public Task SetShowTextWhileSpeakingAsync(bool show) => SaveAsync(
        current => current with { ShowTextWhileSpeaking = show },
        show ? "Showing text while speaking" : "Not showing text while speaking");

    public Task SetPasteWhereStartedAsync(bool whereStarted) => SaveAsync(
        current => current with { PasteWhereStarted = whereStarted },
        whereStarted ? "Pasting into the app where recording started" : "Pasting into the focused app");

    public Task SetPasteTextAsync(bool paste) => SaveAsync(
        current => current with { PasteText = paste },
        paste ? "Pasting text into the focused app" : "Not pasting text");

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

    public Task SetCloseToTrayAsync(bool toTray) => SaveAsync(
        current => current with { CloseToTray = toTray },
        toTray ? "Closing the window hides it to the system tray" : "Closing the window quits the app");

    public Task SetCloseToTrayHintShownAsync()
    {
        // Set at once, so a second close before the save finishes doesn't show the hint again.
        CloseToTrayHintShown = true;

        return SaveAsync(current => current with { CloseToTrayHintShown = true }, "Told that the app keeps running in the tray");
    }

    public Task SetAnimationsAsync(bool enabled) => SaveAsync(
        current => current with { Animations = enabled },
        enabled ? "Animations on" : "Animations off");

    public async Task ResetAsync()
    {
        var before = _settings.Load().DisplayLanguage;

        await Task.Run(() => _settings.Update(current => new AppSettings
        {
            ActiveModelId = current.ActiveModelId,
            GpuModelIds = current.GpuModelIds,
            FavoriteModelIds = current.FavoriteModelIds,
            DownloadingModelIds = current.DownloadingModelIds,
            HistoryEnabled = current.HistoryEnabled,
            HistoryLimit = current.HistoryLimit,
            Vocabulary = current.Vocabulary,
            Replacements = current.Replacements,
        }));
        await SetStartWithWindowsAsync(true);
        _log.Write("Settings reset to their defaults");

        if (before is not null)
        {
            UseDisplayLanguage(null);
            DisplayLanguageChanged?.Invoke(this, EventArgs.Empty);
        }
    }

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
    /// English first, then the active model's other languages, each in its own name but ordered by English name.
    /// Detect automatically comes first when the model can tell the language itself; a model that can't has no
    /// such choice, as it would only mean its default language. With no active model, every language in the
    /// catalog, so the choice is ready before the first download.
    /// </summary>
    private IReadOnlyList<LanguageOption> Languages(ModelInfo? active)
    {
        var codes = active?.Languages ?? _catalog.Models.SelectMany(model => model.Languages).Distinct().ToList();
        var options = LanguageOrder.EnglishFirst(
                codes.Select(code => new LanguageOption(code, LanguageName.NativeOf(code), LanguageName.Of(code))),
                option => option.EnglishName!)
            .ToList();

        if (active is not { DetectsLanguage: false })
        {
            options.Insert(0, new LanguageOption(null, Strings.Settings_LanguageAuto));
        }

        return options;
    }

    /// <summary>Following Windows first, then each translation by its own name, such as "Deutsch".</summary>
    private static IReadOnlyList<LanguageOption> DisplayLanguages() =>
        Translations.Cultures
            .Select(culture => new LanguageOption(culture, LanguageName.NativeOf(culture)))
            .Prepend(new LanguageOption(null, Strings.Settings_WindowsDefault))
            .ToList();

    /// <summary>
    /// The Windows default first, named after the device it is now, then the connected microphones by name. A saved
    /// microphone that is unplugged stays listed as not connected, so the choice isn't lost.
    /// </summary>
    private IReadOnlyList<MicrophoneOption> Microphones(string? savedId)
    {
        var current = _microphones.Default();
        var options = new List<MicrophoneOption>
        {
            new(null, current is null ? Strings.Settings_WindowsDefault : string.Format(Strings.Settings_WindowsDefaultNamed, current.Name)),
        };
        var devices = _microphones.List();

        options.AddRange(devices
            .OrderBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(device => new MicrophoneOption(device.Id, device.Name)));

        if (savedId is not null && devices.All(device => device.Id != savedId))
        {
            options.Add(new MicrophoneOption(savedId, Strings.Settings_NotConnected));
        }

        return options;
    }

    // Sets the culture Strings reads its text in, for every thread at once. Thread cultures don't work for this: the
    // UI thread has the Windows language set as its own, which outranks a process-wide default, and a change to
    // CurrentUICulture flows with async calls, so one made inside an async method is undone when it returns.
    // Null reads the text in each thread's language, which is the Windows display language.
    private static void UseDisplayLanguage(string? culture) =>
        Strings.Culture = culture is not null && Translations.Cultures.Contains(culture)
            ? CultureInfo.GetCultureInfo(culture)
            : null;

    private Task SaveAsync(Func<AppSettings, AppSettings> change, string message) => _settings.SaveAsync(_log, change, message);

    private void OnSettingsChanged(AppSettings settings)
    {
        MinimizeToTray = settings.MinimizeToTray;
        StartMinimized = settings.StartMinimized;
        CloseToTray = settings.CloseToTray;
        CloseToTrayHintShown = settings.CloseToTrayHintShown;
        Animations = settings.Animations;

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
