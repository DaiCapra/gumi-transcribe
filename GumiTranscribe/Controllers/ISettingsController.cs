namespace GumiTranscribe.Controllers;

/// <param name="Code">A code such as "de", or null for automatic.</param>
public sealed record LanguageOption(string? Code, string Name);

/// <param name="Language">The chosen language's code, or null for automatic.</param>
/// <param name="Languages">Automatic first, then the active model's languages by name.</param>
public sealed record SettingsState(
    string? Language,
    IReadOnlyList<LanguageOption> Languages,
    string DataFolder,
    bool UseGpu,
    bool StartWithWindows = false,
    bool MinimizeToTray = true,
    bool StartMinimized = true);

/// <summary>Every method does its disk work off the caller's thread, so the UI can call them directly.</summary>
public interface ISettingsController
{
    /// <summary>Raised when the active model changes, and with it the languages to choose from. Any thread.</summary>
    event EventHandler? LanguagesChanged;

    /// <summary>Whether minimizing hides the window to the system tray. Read from memory, so cheap on any thread.</summary>
    bool MinimizeToTray { get; }

    /// <summary>Whether the app starts minimized. Read from memory, so cheap on any thread.</summary>
    bool StartMinimized { get; }

    Task<SettingsState> GetSettingsAsync();

    /// <summary>Saves the language to transcribe, or null for automatic.</summary>
    Task SetLanguageAsync(string? code);

    /// <summary>Runs the model on the GPU when there is one. The model reloads at once.</summary>
    Task SetUseGpuAsync(bool useGpu);

    /// <summary>Starts the app when the user signs in to Windows.</summary>
    Task SetStartWithWindowsAsync(bool enabled);

    /// <summary>Minimizes to the system tray instead of the taskbar.</summary>
    Task SetMinimizeToTrayAsync(bool toTray);

    /// <summary>Starts the app minimized instead of with its window open.</summary>
    Task SetStartMinimizedAsync(bool minimized);

    /// <summary>Shows the data folder in File Explorer.</summary>
    Task OpenDataFolderAsync();
}
