namespace GumikoTranscribe.Controllers;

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
/// <param name="SpeedScore">Rough speed, 0 to 100, higher is faster.</param>
/// <param name="AccuracyScore">Rough accuracy, 0 to 100, higher is more accurate.</param>
/// <param name="RanOnGpu">True when the model has loaded on the GPU on this machine.</param>
/// <param name="IsFavorite">True when the model is starred as a favorite.</param>
/// <param name="RunsOnGpu">True when the model can run on a GPU, as measured by the benchmark.</param>
public sealed record ModelState(
    string Id,
    string Name,
    string Description,
    long SizeBytes,
    ModelStatus Status,
    long DownloadedBytes,
    string? Error,
    int SpeedScore = 0,
    int AccuracyScore = 0,
    IReadOnlyList<string>? Languages = null,
    bool RanOnGpu = false,
    bool IsFavorite = false,
    bool RunsOnGpu = false);

/// <summary>A model family's maker and license, for credits.</summary>
public sealed record ModelCredit(string Family, string Author, string License, string Url);

/// <summary>The Models tab's filters, kept between runs.</summary>
/// <param name="Language">Code of the language shown, or null for every language.</param>
public sealed record ModelFilters(string? Language, HardwareFilter Hardware);

/// <summary>The Models tab's sort, kept between runs.</summary>
public sealed record ModelSort(ModelSortColumn Column, bool Descending);

/// <summary>
/// Every method that touches the disk or network is async and does that work off the
/// caller's thread, so the UI can call them directly.
/// </summary>
public interface IModelsController
{
    /// <summary>Raised when any model's state changes. May be raised on any thread.</summary>
    event EventHandler? Changed;

    /// <summary>All catalog models, in catalog order.</summary>
    Task<IReadOnlyList<ModelState>> GetModelsAsync();

    /// <summary>Each model family once, in catalog order.</summary>
    IReadOnlyList<ModelCredit> GetCredits();

    /// <summary>
    /// Downloads a model and completes when the download ends, however it ends. A failure is
    /// reported through <see cref="ModelState.Error"/>, not thrown. Does nothing if the model
    /// is already downloading or downloaded.
    /// </summary>
    Task DownloadAsync(string id);

    void CancelDownload(string id);

    /// <summary>
    /// Starts again, in the background, the downloads that were running when the app last closed. Cancelled
    /// and failed downloads stay as they are.
    /// </summary>
    void ResumeDownloads();

    /// <summary>Deletes the model's files. Clears the active choice if it was the active model.</summary>
    Task DeleteAsync(string id);

    Task<ModelFilters> GetFiltersAsync();

    Task SetFiltersAsync(ModelFilters filters);

    /// <summary>The last sort chosen, or status with ready-to-use models first.</summary>
    Task<ModelSort> GetSortAsync();

    Task SetSortAsync(ModelSort sort);

    /// <summary>Makes a downloaded model the active one. Throws <see cref="InvalidOperationException"/> if it is not downloaded.</summary>
    Task SetActiveAsync(string id);

    /// <summary>Stars or unstars a model as a favorite.</summary>
    Task SetFavoriteAsync(string id, bool favorite);
}
