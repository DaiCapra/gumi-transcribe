namespace GumiTranscribe.Controllers;

/// <param name="Code">A code such as "de", or null for automatic.</param>
/// <param name="Name">What to show, such as "Deutsch".</param>
/// <param name="EnglishName">The English name, such as "German", which search also matches; null when it is Name.</param>
public sealed record LanguageOption(string? Code, string Name, string? EnglishName = null);

/// <param name="Id">Windows' endpoint id, or null for the Windows default.</param>
public sealed record MicrophoneOption(string? Id, string Name);

/// <param name="Language">The chosen language's code, or null for automatic.</param>
/// <param name="Languages">Automatic first, then the active model's languages in their own names, ordered by English name.</param>
/// <param name="Microphone">The chosen microphone's id, or null for the Windows default.</param>
/// <param name="Microphones">The Windows default first, then the connected microphones by name.</param>
/// <param name="DisplayLanguage">The culture name the app's text is shown in, or null to follow Windows.</param>
/// <param name="DisplayLanguages">Following Windows first, then the languages the app is translated to.</param>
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
    IReadOnlyList<MicrophoneOption>? Microphones = null,
    bool SkipSilence = true,
    bool TranscribeWhileSpeaking = true,
    bool ShowTextWhileSpeaking = true,
    string? DisplayLanguage = null,
    IReadOnlyList<LanguageOption>? DisplayLanguages = null,
    bool Animations = true);

/// <summary>Every method does its disk work off the caller's thread, so the UI can call them directly.</summary>
public interface ISettingsController
{
    /// <summary>Raised when the active model changes, and with it the languages to choose from. Any thread.</summary>
    event EventHandler? LanguagesChanged;

    /// <summary>Whether minimizing hides the window to the system tray. Read from memory, so cheap on any thread.</summary>
    bool MinimizeToTray { get; }

    /// <summary>Whether the app starts minimized. Read from memory, so cheap on any thread.</summary>
    bool StartMinimized { get; }

    /// <summary>Whether the app animates. Read from memory, so cheap on any thread.</summary>
    bool Animations { get; }

    Task<SettingsState> GetSettingsAsync();

    /// <summary>Saves the language to transcribe, or null for automatic.</summary>
    Task SetLanguageAsync(string? code);

    /// <summary>
    /// Raised on the thread that called <see cref="SetDisplayLanguageAsync"/>, once text read from Strings comes in
    /// the new language, so the views can show it again.
    /// </summary>
    event EventHandler? DisplayLanguageChanged;

    /// <summary>Reads the app's text in the saved display language from now on. Call it at startup.</summary>
    void ApplyDisplayLanguage();

    /// <summary>
    /// Switches the app's text to a language at once, or to the Windows language for null, and saves the choice.
    /// </summary>
    Task SetDisplayLanguageAsync(string? culture);

    /// <summary>Lists the microphones again, for when one was plugged in or out since <see cref="GetSettingsAsync"/>.</summary>
    Task<IReadOnlyList<MicrophoneOption>> GetMicrophonesAsync();

    /// <summary>Saves the microphone to record from, or null for the Windows default.</summary>
    Task SetMicrophoneAsync(string? id);

    /// <summary>Runs the model on the GPU when there is one. The model reloads at once.</summary>
    Task SetUseGpuAsync(bool useGpu);

    /// <summary>Leaves out the quiet around speech, and skips clips without any.</summary>
    Task SetSkipSilenceAsync(bool skip);

    /// <summary>Transcribes long clips in pieces while they are recorded.</summary>
    Task SetTranscribeWhileSpeakingAsync(bool whileSpeaking);

    /// <summary>Shows the text so far above the recording bar, while transcribing while speaking.</summary>
    Task SetShowTextWhileSpeakingAsync(bool show);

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

    /// <summary>Turns the app's animations on or off. Takes effect at once.</summary>
    Task SetAnimationsAsync(bool enabled);

    /// <summary>Shows the data folder in File Explorer.</summary>
    Task OpenDataFolderAsync();
}
