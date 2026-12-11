namespace GumikoTranscribe.Data;

/// <summary>Where the model runs. Chosen when a model loads, never per clip.</summary>
public enum Accelerator
{
    Cpu,

    /// <summary>The first GPU Vulkan lists, falling back to the CPU when there is none or it fails to load.</summary>
    Gpu,
}

/// <summary>
/// Keeps one speech model loaded and turns 16 kHz mono clips into text. Calls are serialized:
/// a clip waits for a load or another clip in progress. All work runs off the caller's thread.
/// </summary>
public interface ITranscriber
{
    /// <summary>Path of the loaded model, or null when none is loaded.</summary>
    string? LoadedModelPath { get; }

    /// <summary>True when the loaded model runs on a GPU.</summary>
    bool UsesGpu { get; }

    /// <summary>Where the loaded model runs, such as "NVIDIA GeForce GTX 1650" or "CPU", or null when none is loaded.</summary>
    string? Device { get; }

    /// <summary>
    /// Loads a model, replacing the current one. Does nothing when that model was already asked for with
    /// the same accelerator, so a GPU that failed is not retried until the accelerator changes.
    /// </summary>
    Task LoadAsync(string modelPath, Accelerator accelerator, CancellationToken cancellationToken = default);

    /// <summary>Frees the loaded model, if any.</summary>
    Task UnloadAsync();

    /// <summary>Transcribes a clip with the loaded model.</summary>
    /// <param name="language">A code the model lists, such as "en", or null to let the model detect it.</param>
    /// <param name="vocabulary">
    /// Terms the model should spell this way, most important first, or null for none. Models that take no word
    /// list ignore it.
    /// </param>
    /// <exception cref="InvalidOperationException">No model is loaded, or the model failed.</exception>
    Task<string> TranscribeAsync(
        float[] samples,
        string? language = null,
        IReadOnlyList<string>? vocabulary = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Like <see cref="TranscribeAsync"/>, but any other call waiting for the model goes first, such as a clip's
    /// own pieces ahead of a preview. One already running still finishes.
    /// </summary>
    Task<string> TranscribeInBackgroundAsync(
        float[] samples,
        string? language = null,
        IReadOnlyList<string>? vocabulary = null,
        CancellationToken cancellationToken = default);
}
