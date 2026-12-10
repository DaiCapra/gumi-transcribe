using System.IO;
using System.Text.Json;

namespace GumiTranscribe.Data;

/// <summary>
/// Reads and writes the app's indented JSON files. Antivirus, search indexing and cloud sync can hold a file
/// for a moment, so each file step is tried a few times before its error is let through.
/// </summary>
internal static class JsonFile
{
    private static readonly JsonSerializerOptions _options = new() { WriteIndented = true };
    private static readonly TimeSpan[] _retryDelays = [TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(400)];

    /// <summary>The file's contents, or null when it is missing or holds "null".</summary>
    /// <exception cref="JsonException">The file is not valid JSON for <typeparamref name="T"/>.</exception>
    /// <exception cref="IOException">The file stayed locked.</exception>
    public static T? Read<T>(string path) where T : class
    {
        var text = Retry(() => File.Exists(path) ? File.ReadAllText(path) : null);

        return text is null ? null : JsonSerializer.Deserialize<T>(text, _options);
    }

    /// <summary>
    /// The file's contents, or <paramref name="empty"/> when it is missing or not valid JSON. An unreadable file
    /// is set aside (see <see cref="SetAside"/>) rather than overwritten by the next save, so it can still be fixed by hand.
    /// </summary>
    /// <exception cref="IOException">The file stayed locked.</exception>
    public static T ReadOrSetAside<T>(string path, Func<T> empty) where T : class
    {
        try
        {
            return Read<T>(path) ?? empty();
        }
        catch (JsonException)
        {
            SetAside(path);
            return empty();
        }
    }

    /// <summary>
    /// Writes to a temp file first and then swaps it in, so a crash mid-write can't leave a half-written file.
    /// Creates the folder when needed.
    /// </summary>
    public static void Write<T>(string path, T value)
    {
        var json = JsonSerializer.Serialize(value, _options);
        var temp = path + ".tmp";

        Retry(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temp, json);
            File.Move(temp, path, overwrite: true);
        });
    }

    /// <summary>
    /// Renames an unreadable file to end in ".unreadable", replacing an older one, so the next save can't
    /// overwrite what might still be fixed by hand.
    /// </summary>
    public static void SetAside(string path) => Retry(() => File.Move(path, path + ".unreadable", overwrite: true));

    /// <summary>Runs <paramref name="step"/>, trying again after a short wait when a file is busy.</summary>
    internal static void Retry(Action step) =>
        Retry(() =>
        {
            step();
            return true;
        });

    /// <summary>Runs <paramref name="step"/>, trying again after a short wait when a file is busy.</summary>
    internal static T Retry<T>(Func<T> step)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return step();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       && ex is not FileNotFoundException and not DirectoryNotFoundException
                                       && attempt < _retryDelays.Length)
            {
                Thread.Sleep(_retryDelays[attempt]);
            }
        }
    }
}
