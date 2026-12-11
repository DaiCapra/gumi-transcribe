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

    /// <summary>The user's corrected sentences, encrypted for the current Windows user.</summary>
    public string CorrectionsFile => Path.Combine(Root, "corrections.dat");

    public string CrashLogFile => Path.Combine(Root, "logs", "crash.log");

    public static AppPaths Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GumikoTranscribe"));

    /// <summary>Where the app kept its files before it was renamed from Gumi Transcribe.</summary>
    public static string OldRoot { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GumiTranscribe");

    /// <summary>
    /// Deletes <see cref="Root"/> and everything in it: settings, history, models and logs. Files that can't be
    /// deleted, such as one still open, are left, and the rest still go.
    /// </summary>
    public void Delete()
    {
        if (!Directory.Exists(Root))
        {
            return;
        }

        try
        {
            Directory.Delete(Root, recursive: true);
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>Moves the files from <paramref name="oldRoot"/> into <see cref="Root"/>, unless it already exists.</summary>
    public void MoveFrom(string oldRoot)
    {
        if (Directory.Exists(oldRoot) && !Directory.Exists(Root))
        {
            Directory.Move(oldRoot, Root);
        }
    }
}
