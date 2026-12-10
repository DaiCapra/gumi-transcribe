using System.IO;
using System.Text.Json;

namespace GumiTranscribe.Data;

/// <summary>Reads and writes the app's indented JSON files.</summary>
internal static class JsonFile
{
    private static readonly JsonSerializerOptions _options = new() { WriteIndented = true };

    /// <summary>The file's contents, or null when it is missing or holds "null".</summary>
    /// <exception cref="JsonException">The file is not valid JSON for <typeparamref name="T"/>.</exception>
    public static T? Read<T>(string path) where T : class =>
        File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), _options) : null;

    /// <summary>
    /// Writes to a temp file first and then swaps it in, so a crash mid-write can't leave a half-written file.
    /// Creates the folder when needed.
    /// </summary>
    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, _options));
        File.Move(temp, path, overwrite: true);
    }
}
