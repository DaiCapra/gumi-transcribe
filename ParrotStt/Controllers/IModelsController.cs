namespace ParrotStt.Controllers;

public enum ModelStatus
{
    NotDownloaded,
    Downloading,
    Downloaded,
    Active,
}

/// <summary>A model and its current state, flattened so Presentation needs nothing from Data.</summary>
/// <param name="DownloadedBytes">Bytes on disk so far: live while downloading, the partial file size otherwise.</param>
/// <param name="Error">Short message from the last failed download, or null.</param>
public sealed record ModelState(
    string Id,
    string Name,
    string Description,
    long SizeBytes,
    ModelStatus Status,
    long DownloadedBytes,
    string? Error);

public interface IModelsController
{
    /// <summary>Raised when any model's state changes. May be raised on any thread.</summary>
    event EventHandler? Changed;

    /// <summary>All catalog models, in catalog order.</summary>
    IReadOnlyList<ModelState> GetModels();

    /// <summary>
    /// Downloads a model and completes when the download ends, however it ends. A failure is
    /// reported through <see cref="ModelState.Error"/>, not thrown. Does nothing if the model
    /// is already downloading or downloaded.
    /// </summary>
    Task DownloadAsync(string id);

    void CancelDownload(string id);

    /// <summary>Deletes the model's files. Clears the active choice if it was the active model.</summary>
    void Delete(string id);

    /// <summary>Makes a downloaded model the active one. Throws <see cref="InvalidOperationException"/> if it is not downloaded.</summary>
    void SetActive(string id);
}
