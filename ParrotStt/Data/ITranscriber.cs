namespace ParrotStt.Data;

/// <summary>Where the model runs. Chosen when a model loads, never per clip. GPU options are added later.</summary>
public enum Accelerator
{
    Cpu,
}

/// <summary>
/// Keeps one speech model loaded and turns 16 kHz mono clips into text. Calls are serialized:
/// a clip waits for a load or another clip in progress. All work runs off the caller's thread.
/// </summary>
public interface ITranscriber
{
    /// <summary>Path of the loaded model, or null when none is loaded.</summary>
    string? LoadedModelPath { get; }

    /// <summary>The native runtime that loaded, such as "Cpu", or null when none is loaded.</summary>
    string? Runtime { get; }

    /// <summary>Loads a model, replacing the current one. Does nothing when that model is already loaded the same way.</summary>
    Task LoadAsync(string modelPath, Accelerator accelerator, CancellationToken cancellationToken = default);

    /// <summary>Frees the loaded model, if any.</summary>
    Task UnloadAsync();

    /// <summary>Transcribes a clip with the loaded model. The language is detected.</summary>
    /// <exception cref="InvalidOperationException">No model is loaded.</exception>
    Task<string> TranscribeAsync(float[] samples, CancellationToken cancellationToken = default);
}
