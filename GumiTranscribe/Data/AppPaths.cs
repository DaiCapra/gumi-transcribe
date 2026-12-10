using System.IO;

namespace GumiTranscribe.Data;

/// <summary>Where the app keeps its files. Tests pass a temp folder as the root.</summary>
public sealed record AppPaths(string Root)
{
    public string ModelsFolder => Path.Combine(Root, "models");

    public string SettingsFile => Path.Combine(Root, "settings.json");

    public string HistoryFolder => Path.Combine(Root, "history");

    public string HistoryFile => Path.Combine(HistoryFolder, "history.json");

    public string CrashLogFile => Path.Combine(Root, "logs", "crash.log");

    public static AppPaths Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GumiTranscribe"));
}
