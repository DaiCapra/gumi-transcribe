namespace ParrotStt.Controllers;

public sealed record SettingsState(string ModelRepository, string DefaultModelRepository, string DataFolder);

public interface ISettingsController
{
    SettingsState GetSettings();

    /// <summary>Saves the repository ("owner/name"). Returns false and saves nothing when it is not valid.</summary>
    bool TrySetModelRepository(string repository);

    /// <summary>Shows the data folder in File Explorer.</summary>
    void OpenDataFolder();
}
