namespace ParrotStt.Controllers;

public sealed record SettingsState(string ModelRepository, string DefaultModelRepository, string DataFolder);

/// <summary>Every method does its disk work off the caller's thread, so the UI can call them directly.</summary>
public interface ISettingsController
{
    Task<SettingsState> GetSettingsAsync();

    /// <summary>Saves the repository ("owner/name"). Returns false and saves nothing when it is not valid.</summary>
    Task<bool> TrySetModelRepositoryAsync(string repository);

    /// <summary>Shows the data folder in File Explorer.</summary>
    Task OpenDataFolderAsync();
}
