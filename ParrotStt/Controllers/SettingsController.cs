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
    public Task<SettingsState> GetSettingsAsync() => Task.Run(() =>
        new SettingsState(settings.Load().ModelRepository, ModelRepository.Default, paths.Root));

    public Task<bool> TrySetModelRepositoryAsync(string repository)
    {
        repository = repository.Trim();
        if (!ModelRepository.IsValid(repository))
        {
            return Task.FromResult(false);
        }

        return Task.Run(() =>
        {
            settings.Update(current => current with { ModelRepository = repository });
            log.Write($"Model repository set to {repository}");

            return true;
        });
    }

    public Task OpenDataFolderAsync() => Task.Run(() =>
    {
        try
        {
            folders.Open(paths.Root);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            log.Write($"Could not open the data folder: {ex.Message}");
        }
    });
}
