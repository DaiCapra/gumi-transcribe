using System.Diagnostics;
using System.IO;
using System.Net.Http;
using GumiTranscribe.Data;

namespace GumiTranscribe.Controllers;

public sealed class ModelsController(
    IModelCatalog catalog,
    IModelStore store,
    IModelDownloader downloader,
    ISettingsStore settings,
    IAppLog log) : IModelsController
{
    private static readonly TimeSpan _progressInterval = TimeSpan.FromMilliseconds(100);

    private readonly object _lock = new();
    private readonly Dictionary<string, RunningDownload> _downloads = [];
    private readonly Dictionary<string, string> _errors = [];

    public event EventHandler? Changed;

    public Task<IReadOnlyList<ModelState>> GetModelsAsync() => Task.Run(GetModels);

    public async Task DownloadAsync(string id)
    {
        var model = Find(id);
        var download = new RunningDownload();

        // Registered before any waiting, so a second call for the same model returns at once.
        lock (_lock)
        {
            if (_downloads.ContainsKey(id))
            {
                return;
            }

            _errors.Remove(id);
            _downloads[id] = download;
        }

        // Everything else reads the disk or network, so it runs off the caller's thread.
        await Task.Run(() => RunDownloadAsync(model, download));
    }

    public void CancelDownload(string id)
    {
        Find(id);
        CancelRunning(id, deleteWhenDone: false);
    }

    public Task DeleteAsync(string id)
    {
        var model = Find(id);

        // A running download still holds the partial file open, so it deletes the files
        // itself once the cancellation has gone through.
        if (CancelRunning(id, deleteWhenDone: true))
        {
            return Task.CompletedTask;
        }

        return Task.Run(() =>
        {
            DeleteFiles(model);
            RaiseChanged();
        });
    }

    public Task SetActiveAsync(string id)
    {
        var model = Find(id);

        return Task.Run(() =>
        {
            if (!store.IsDownloaded(model))
            {
                throw new InvalidOperationException($"Model '{id}' is not downloaded.");
            }

            settings.Update(current => current with { ActiveModelId = id });
            log.Write($"{model.Name} is now the active model");
            RaiseChanged();
        });
    }

    private IReadOnlyList<ModelState> GetModels()
    {
        Dictionary<string, long> downloading;
        Dictionary<string, string> errors;
        lock (_lock)
        {
            downloading = _downloads.ToDictionary(pair => pair.Key, pair => pair.Value.DownloadedBytes);
            errors = new Dictionary<string, string>(_errors);
        }

        var activeId = settings.Load().ActiveModelId;

        return catalog.Models
            .Select(model => ToState(model, activeId, downloading, errors))
            .ToList();
    }

    private async Task RunDownloadAsync(ModelInfo model, RunningDownload download)
    {
        try
        {
            if (store.IsDownloaded(model))
            {
                return;
            }

            download.DownloadedBytes = store.GetPartialSize(model);
            log.Write($"Downloading {model.Name}");
            RaiseChanged();

            var progress = new SyncProgress(p => OnProgress(model.Id, download, p));
            await downloader.DownloadAsync(model, progress, download.Cancellation.Token).ConfigureAwait(false);
            log.Write($"Downloaded {model.Name}");
            ActivateIfNoneActive(model);
        }
        catch (OperationCanceledException)
        {
            log.Write($"Cancelled the download of {model.Name}");
        }
        catch (Exception ex)
        {
            log.Write($"Download of {model.Name} failed: {ex.Message}");

            lock (_lock)
            {
                _errors[model.Id] = Describe(ex);
            }
        }
        finally
        {
            lock (_lock)
            {
                if (_downloads.TryGetValue(model.Id, out var current) && current == download)
                {
                    _downloads.Remove(model.Id);
                }
            }

            if (download.DeleteWhenDone)
            {
                DeleteFiles(model);
            }

            RaiseChanged();
        }
    }

    private ModelState ToState(
        ModelInfo model,
        string? activeId,
        Dictionary<string, long> downloading,
        Dictionary<string, string> errors)
    {
        var error = errors.GetValueOrDefault(model.Id);

        if (downloading.TryGetValue(model.Id, out var bytes))
        {
            return CreateState(model, ModelStatus.Downloading, bytes, error);
        }

        if (store.IsDownloaded(model))
        {
            var status = model.Id == activeId ? ModelStatus.Active : ModelStatus.Downloaded;
            return CreateState(model, status, model.SizeBytes, error);
        }

        return CreateState(model, ModelStatus.NotDownloaded, store.GetPartialSize(model), error);
    }

    private static ModelState CreateState(ModelInfo model, ModelStatus status, long downloadedBytes, string? error) =>
        new(
            model.Id,
            model.Name,
            model.Description,
            model.SizeBytes,
            status,
            downloadedBytes,
            error,
            model.SpeedScore,
            model.AccuracyScore,
            model.Languages);

    private void OnProgress(string id, RunningDownload download, DownloadProgress progress)
    {
        lock (_lock)
        {
            download.DownloadedBytes = progress.DownloadedBytes;

            if (!_downloads.TryGetValue(id, out var current) || current != download)
            {
                return;
            }

            if (Stopwatch.GetElapsedTime(download.LastRaisedAt) < _progressInterval)
            {
                return;
            }

            download.LastRaisedAt = Stopwatch.GetTimestamp();
        }

        RaiseChanged();
    }

    private void ActivateIfNoneActive(ModelInfo model)
    {
        // One atomic update, so two downloads finishing together cannot both become active.
        var updated = settings.Update(current =>
        {
            var active = catalog.Models.FirstOrDefault(m => m.Id == current.ActiveModelId);

            return active is not null && store.IsDownloaded(active)
                ? current
                : current with { ActiveModelId = model.Id };
        });

        if (updated.ActiveModelId == model.Id)
        {
            log.Write($"{model.Name} is now the active model");
        }
    }

    private void DeleteFiles(ModelInfo model)
    {
        try
        {
            store.Delete(model);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"Could not delete {model.Name}: {ex.Message}");

            lock (_lock)
            {
                _errors[model.Id] = "The model could not be deleted because its file is in use.";
            }

            return;
        }

        log.Write($"Deleted {model.Name}");

        lock (_lock)
        {
            _errors.Remove(model.Id);
        }

        settings.Update(current =>
            current.ActiveModelId == model.Id ? current with { ActiveModelId = null } : current);
    }

    /// <summary>Returns true when a download was running.</summary>
    private bool CancelRunning(string id, bool deleteWhenDone)
    {
        CancellationTokenSource cancellation;
        lock (_lock)
        {
            if (!_downloads.TryGetValue(id, out var download))
            {
                return false;
            }

            download.DeleteWhenDone |= deleteWhenDone;
            cancellation = download.Cancellation;
        }

        // Cancelled outside the lock: cancellation callbacks can run the download's
        // completion inline, which raises Changed.
        cancellation.Cancel();

        return true;
    }

    private ModelInfo Find(string id) =>
        catalog.Models.FirstOrDefault(m => m.Id == id)
        ?? throw new ArgumentException($"Unknown model '{id}'.", nameof(id));

    private static string Describe(Exception ex) => ex switch
    {
        ModelChecksumException => "The downloaded file was corrupted. Please try again.",
        HttpRequestException or IOException => "The download failed. Check your internet connection and try again.",
        _ => ex.Message,
    };

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    // The token source is never disposed: it has no timer, and disposing it would race
    // with a concurrent CancelDownload.
    private sealed class RunningDownload
    {
        public CancellationTokenSource Cancellation { get; } = new();

        public long DownloadedBytes { get; set; }

        public long LastRaisedAt { get; set; }

        public bool DeleteWhenDone { get; set; }
    }

    // Progress<T> posts to the captured SynchronizationContext; this reports inline instead.
    private sealed class SyncProgress(Action<DownloadProgress> report) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value) => report(value);
    }
}
