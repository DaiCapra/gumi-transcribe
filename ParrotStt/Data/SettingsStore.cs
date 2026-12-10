using System.IO;
using System.Text.Json;

namespace ParrotStt.Data;

public sealed class SettingsStore(AppPaths paths) : ISettingsStore
{
    private static readonly JsonSerializerOptions _options = new() { WriteIndented = true };

    private readonly AppPaths _paths = paths;
    private readonly object _lock = new();
    private AppSettings? _cached;

    // Cached because the catalog and controllers load settings many times a second during a download.
    public AppSettings Load()
    {
        lock (_lock)
        {
            return _cached ??= Read();
        }
    }

    public void Save(AppSettings settings) => Update(_ => settings);

    public AppSettings Update(Func<AppSettings, AppSettings> change)
    {
        lock (_lock)
        {
            var settings = change(_cached ??= Read());

            Directory.CreateDirectory(_paths.Root);
            File.WriteAllText(_paths.SettingsFile, JsonSerializer.Serialize(settings, _options));
            _cached = settings;

            return settings;
        }
    }

    private AppSettings Read()
    {
        if (!File.Exists(_paths.SettingsFile))
        {
            return new AppSettings();
        }

        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_paths.SettingsFile), _options)
                ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }
}
