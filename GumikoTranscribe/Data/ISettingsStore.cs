using System.Text.Json;
using System.Text.Json.Serialization;

namespace GumikoTranscribe.Data;

/// <summary>Everything saved in settings.json. Add a property here to persist a new setting.</summary>
public sealed record AppSettings
{
    public string? ActiveModelId { get; init; }

    /// <summary>
    /// Language to transcribe, such as "de", or null for automatic: models that detect the language do,
    /// the others use English.
    /// </summary>
    public string? Language { get; init; }

    /// <summary>
    /// Culture name of the language the app's own text is shown in, such as "en-US", or null to follow Windows.
    /// </summary>
    public string? DisplayLanguage { get; init; }

    /// <summary>The combination held to record.</summary>
    public HotKey HotKey { get; init; } = HotKey.Default;

    /// <summary>Endpoint id of the microphone to record from, or null for the Windows default.</summary>
    public string? MicrophoneId { get; init; }

    /// <summary>
    /// Seconds the microphone stays open after a clip, so the next one starts at once; 0 closes it right away.
    /// Helps Bluetooth headsets, which take a second or more to switch to their microphone. 0 by default.
    /// </summary>
    public int KeepMicrophoneOpenSeconds { get; init; }

    /// <summary>Run the model on the GPU when there is one. The CPU is used otherwise.</summary>
    public bool UseGpu { get; init; } = true;

    /// <summary>Ids of the models that have loaded on the GPU on this machine, which the Models tab marks.</summary>
    public IReadOnlyList<string> GpuModelIds { get; init; } = [];

    /// <summary>Ids of the models starred as favorites on the Models tab.</summary>
    public IReadOnlyList<string> FavoriteModelIds { get; init; } = [];

    /// <summary>
    /// Ids of the models being downloaded. One ends up here only when the app closed mid-download, and that
    /// download resumes on the next start.
    /// </summary>
    public IReadOnlyList<string> DownloadingModelIds { get; init; } = [];

    /// <summary>
    /// Leave out the quiet before and after speech, found by the speech detector, and skip clips without any,
    /// so the model has less audio to work through. On by default.
    /// </summary>
    public bool SkipSilence { get; init; } = true;

    /// <summary>
    /// Transcribe a long clip in pieces, cut at pauses, while it is still recorded, so less is left when the
    /// hotkey is released. On by default.
    /// </summary>
    public bool TranscribeWhileSpeaking { get; init; } = true;

    /// <summary>
    /// While transcribing while speaking, also transcribe the unfinished piece about every second, only to show
    /// the text so far above the recording bar. On by default.
    /// </summary>
    public bool ShowTextWhileSpeaking { get; init; } = true;

    /// <summary>Paste each transcript into the focused app. On by default.</summary>
    public bool PasteText { get; init; } = true;

    /// <summary>
    /// Paste into the window that was in front when recording started, switching to it and back when focus
    /// moved meanwhile. Off pastes wherever the focus is when the text is ready. On by default.
    /// </summary>
    public bool PasteWhereStarted { get; init; } = true;

    /// <summary>Save each transcript to the history folder. Off by default, so nothing is written until asked.</summary>
    public bool HistoryEnabled { get; init; }

    /// <summary>How many transcripts the history keeps, dropping the oldest past it; 0 keeps them all.</summary>
    public int HistoryLimit { get; init; } = 10000;

    /// <summary>Minimizing hides the window to the system tray instead of the taskbar. On by default.</summary>
    public bool MinimizeToTray { get; init; } = true;

    /// <summary>Start minimized, to the tray or the taskbar as <see cref="MinimizeToTray"/> says. Off by default, so a first launch shows the window.</summary>
    public bool StartMinimized { get; init; }

    /// <summary>The window's close button hides it to the system tray instead of quitting. On by default.</summary>
    public bool CloseToTray { get; init; } = true;

    /// <summary>The tray has told the user once that closing the window keeps the app running.</summary>
    public bool CloseToTrayHintShown { get; init; }

    /// <summary>Play a short sound when recording starts and stops. Off by default.</summary>
    public bool PlaySounds { get; init; }

    /// <summary>How loud the sounds play, from 0 (silent) to 100. 50 by default.</summary>
    public int SoundVolume { get; init; } = 50;

    /// <summary>WAV file played when recording starts, or null for the app's own sound.</summary>
    public string? StartSoundFile { get; init; }

    /// <summary>WAV file played when recording stops, or null for the app's own sound.</summary>
    public string? StopSoundFile { get; init; }

    /// <summary>Fade and slide the overlay, pages, list rows and hover colors. On by default.</summary>
    public bool Animations { get; init; } = true;

    /// <summary>The Models tab's language filter, by code, or null for every language.</summary>
    public string? ModelsLanguage { get; init; }

    /// <summary>The Models tab's hardware filter by name, such as "Gpu", or null for all hardware.</summary>
    public string? ModelsHardware { get; init; }

    /// <summary>The column the Models tab is sorted by, such as "Size", or null for status.</summary>
    public string? ModelsSortColumn { get; init; }

    /// <summary>True when the Models tab is sorted high to low, false for low to high, null for never sorted.</summary>
    public bool? ModelsSortDescending { get; init; }

    /// <summary>
    /// Names and terms the model should spell this way, such as "GitHub", most important first. Passed to models
    /// that take a word list; the others ignore it.
    /// </summary>
    public IReadOnlyList<string> Vocabulary { get; init; } = [];

    /// <summary>Phrases the model keeps getting wrong, and what to write instead. Applied to each transcript in order.</summary>
    public IReadOnlyList<Replacement> Replacements { get; init; } = [];

    /// <summary>
    /// Settings this version doesn't know, such as ones from a newer build, kept so saving here doesn't drop them.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; init; }
}

/// <summary>Writes <paramref name="Written"/> wherever a transcript has <paramref name="Heard"/> as whole words, in any case.</summary>
public sealed record Replacement(string Heard, string Written);

public interface ISettingsStore
{
    /// <summary>Raised with the new settings after each save, on the thread that saved.</summary>
    event Action<AppSettings>? Changed;

    /// <summary>Returns the saved settings, or defaults when the file is missing or unreadable.</summary>
    AppSettings Load();

    void Save(AppSettings settings);

    /// <summary>
    /// Changes the settings in one step and saves them. Use this instead of Load then Save,
    /// so two changes made at the same time cannot overwrite each other.
    /// </summary>
    /// <exception cref="System.IO.IOException">The file stayed locked; nothing was saved.</exception>
    AppSettings Update(Func<AppSettings, AppSettings> change);
}
