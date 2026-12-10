namespace GumikoTranscribe.Data;

public readonly record struct DownloadProgress(long DownloadedBytes, long TotalBytes);

/// <summary>Thrown when a finished download does not match the model's SHA-256.</summary>
public sealed class ModelChecksumException(string message) : Exception(message);

public interface IModelDownloader
{
    /// <summary>
    /// Downloads the model to its partial file, resuming if one exists, checks the SHA-256
    /// and promotes it in the store. Cancelling throws <see cref="OperationCanceledException"/>
    /// and keeps the partial file. A bad checksum deletes the partial file and throws
    /// <see cref="ModelChecksumException"/>.
    /// </summary>
    Task DownloadAsync(ModelInfo model, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken);
}
