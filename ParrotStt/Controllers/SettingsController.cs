using System.ComponentModel;
using System.IO;
using ParrotStt.Data;

namespace ParrotStt.Controllers;

public sealed class SettingsController(
    ISettingsStore settings,
    AppPaths paths,
    IFolderOpener folders,
    IAppLog log) : ISettingsController
{
    public SettingsState GetSettings() =>
        new(settings.Load().ModelRepository, ModelRepository.Default, paths.Root);

    public bool TrySetModelRepository(string repository)
    {
        repository = repository.Trim();
        if (!ModelRepository.IsValid(repository))
        {
            return false;
        }

        settings.Save(settings.Load() with { ModelRepository = repository });
        log.Write($"Model repository set to {repository}");

        return true;
    }

    public void OpenDataFolder()
    {
        try
        {
            folders.Open(paths.Root);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            log.Write($"Could not open the data folder: {ex.Message}");
        }
    }
}
