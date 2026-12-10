using System.IO;

namespace GumikoTranscribe.Data;

/// <summary>Where the app keeps its files. Tests pass a temp folder as the root.</summary>
public sealed record AppPaths(string Root)
{
    public string ModelsFolder => Path.Combine(Root, "models");

    public string SettingsFile => Path.Combine(Root, "settings.json");

    public string HistoryFolder => Path.Combine(Root, "history");

    /// <summary>The history, encrypted for the current Windows user.</summary>
    public string HistoryFile => Path.Combine(HistoryFolder, "history.dat");

    /// <summary>Where older versions kept the history unencrypted. Moved into <see cref="HistoryFile"/> on the next save.</summary>
    public string PlainHistoryFile => Path.Combine(HistoryFolder, "history.json");

    public string CrashLogFile => Path.Combine(Root, "logs", "crash.log");

    public static AppPaths Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GumikoTranscribe"));
}
