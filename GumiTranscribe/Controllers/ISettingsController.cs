namespace GumiTranscribe.Controllers;

/// <param name="Code">A code such as "de", or null for automatic.</param>
public sealed record LanguageOption(string? Code, string Name);

/// <param name="Id">Windows' endpoint id, or null for the Windows default.</param>
public sealed record MicrophoneOption(string? Id, string Name);

/// <param name="Language">The chosen language's code, or null for automatic.</param>
/// <param name="Languages">Automatic first, then the active model's languages by name.</param>
/// <param name="Microphone">The chosen microphone's id, or null for the Windows default.</param>
/// <param name="Microphones">The Windows default first, then the connected microphones by name.</param>
public sealed record SettingsState(
    string? Language,
    IReadOnlyList<LanguageOption> Languages,
    string DataFolder,
    bool UseGpu,
    bool StartWithWindows = false,
    bool MinimizeToTray = true,
    bool StartMinimized = true,
    bool PasteText = true,
    bool PasteWhereStarted = true,
    string? Microphone = null,
    IReadOnlyList<MicrophoneOption>? Microphones = null);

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

    /// <summary>Lists the microphones again, for when one was plugged in or out since <see cref="GetSettingsAsync"/>.</summary>
    Task<IReadOnlyList<MicrophoneOption>> GetMicrophonesAsync();

    /// <summary>Saves the microphone to record from, or null for the Windows default.</summary>
    Task SetMicrophoneAsync(string? id);

    /// <summary>Runs the model on the GPU when there is one. The model reloads at once.</summary>
    Task SetUseGpuAsync(bool useGpu);

    /// <summary>Pastes each transcript into the focused app.</summary>
    Task SetPasteTextAsync(bool paste);

    /// <summary>Pastes into the app where recording started, even if the focus moved meanwhile.</summary>
    Task SetPasteWhereStartedAsync(bool whereStarted);

    /// <summary>Starts the app when the user signs in to Windows.</summary>
    Task SetStartWithWindowsAsync(bool enabled);

    /// <summary>Minimizes to the system tray instead of the taskbar.</summary>
    Task SetMinimizeToTrayAsync(bool toTray);

    /// <summary>Starts the app minimized instead of with its window open.</summary>
    Task SetStartMinimizedAsync(bool minimized);

    /// <summary>Shows the data folder in File Explorer.</summary>
    Task OpenDataFolderAsync();
}
