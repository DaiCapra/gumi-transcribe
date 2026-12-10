using System.IO;
using System.Text.Json;

namespace GumiTranscribe.Data;

public sealed class SettingsStore(AppPaths paths) : ISettingsStore
{
    private readonly object _lock = new();
    private AppSettings? _cached;

    public event Action<AppSettings>? Changed;

    // Cached because the catalog and controllers load settings many times a second during a download.
    public AppSettings Load()
    {
        lock (_lock)
        {
            try
            {
                return _cached ??= Read();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Not cached, so the real settings are read once the file is free again.
                return new AppSettings();
            }
        }
    }

    public void Save(AppSettings settings) => Update(_ => settings);

    public AppSettings Update(Func<AppSettings, AppSettings> change)
    {
        AppSettings settings;

        lock (_lock)
        {
            // A file that can't be read throws here, so defaults never get saved over the real settings.
            settings = change(_cached ??= Read());
            JsonFile.Write(paths.SettingsFile, settings);
            _cached = settings;
        }

        // Outside the lock, so a listener can load settings without waiting on itself.
        Changed?.Invoke(settings);

        return settings;
    }

    /// <exception cref="IOException">The file stayed locked.</exception>
    private AppSettings Read()
    {
        try
        {
            return JsonFile.Read<AppSettings>(paths.SettingsFile) ?? new AppSettings();
        }
        catch (JsonException)
        {
            // Kept aside rather than overwritten by the next save, so it can still be fixed by hand.
            JsonFile.SetAside(paths.SettingsFile);
            return new AppSettings();
        }
    }
}
