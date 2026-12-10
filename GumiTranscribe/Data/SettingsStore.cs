using System.IO;
using System.Text.Json;

namespace GumiTranscribe.Data;

public sealed class SettingsStore(AppPaths paths) : ISettingsStore
{
    private readonly AppPaths _paths = paths;
    private readonly object _lock = new();
    private AppSettings? _cached;

    public event Action<AppSettings>? Changed;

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
        AppSettings settings;

        lock (_lock)
        {
            settings = change(_cached ??= Read());
            JsonFile.Write(_paths.SettingsFile, settings);
            _cached = settings;
        }

        // Outside the lock, so a listener can load settings without waiting on itself.
        Changed?.Invoke(settings);

        return settings;
    }

    private AppSettings Read()
    {
        try
        {
            return JsonFile.Read<AppSettings>(_paths.SettingsFile) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }
}
