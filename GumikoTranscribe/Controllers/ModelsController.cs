using System.Diagnostics;
using System.IO;
using System.Net.Http;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

public sealed class ModelsController : IModelsController
{
    private static readonly TimeSpan _progressInterval = TimeSpan.FromMilliseconds(100);

    private readonly IModelCatalog _catalog;
    private readonly IModelStore _store;
    private readonly IModelDownloader _downloader;
    private readonly ISettingsStore _settings;
    private readonly IAppLog _log;
    private readonly object _lock = new();
    private readonly Dictionary<string, RunningDownload> _downloads = [];
    private readonly Dictionary<string, string> _errors = [];
    private IReadOnlyList<string> _gpuModelIds;

    public ModelsController(
        IModelCatalog catalog,
        IModelStore store,
        IModelDownloader downloader,
        ISettingsStore settings,
        IAppLog log)
    {
        _catalog = catalog;
        _store = store;
        _downloader = downloader;
        _settings = settings;
        _log = log;
        _gpuModelIds = settings.Load().GpuModelIds;
        settings.Changed += OnSettingsChanged;
    }

    public event EventHandler? Changed;

    public Task<IReadOnlyList<ModelState>> GetModelsAsync() => Task.Run(GetModels);

    public IReadOnlyList<ModelCredit> GetCredits() =>
        _catalog.Models
            .Select(m => m.Origin)
            .OfType<ModelOrigin>()
            .Distinct()
            .Select(o => new ModelCredit(o.Family, o.Author, o.License, o.Url.ToString()))
            .ToList();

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

    public void ResumeDownloads()
    {
        var ids = _settings.Load().DownloadingModelIds;

        foreach (var model in _catalog.Models.Where(m => ids.Contains(m.Id)))
        {
            _log.Write($"Resuming the download of {model.Name}");
            _ = DownloadAsync(model.Id);
        }

        // Ids of models no longer in the catalog would otherwise stay forever.
        if (ids.Any(id => _catalog.Find(id) is null))
        {
            _settings.Update(current => current with
            {
                DownloadingModelIds = [.. current.DownloadingModelIds.Where(id => _catalog.Find(id) is not null)],
            });
        }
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
            if (!_store.IsDownloaded(model))
            {
                throw new InvalidOperationException($"Model '{id}' is not downloaded.");
            }

            _settings.Update(current => current with { ActiveModelId = id });
            LogActive(model);
            RaiseChanged();
        });
    }

    public async Task SetFavoriteAsync(string id, bool favorite)
    {
        var model = Find(id);

        await _settings.SaveAsync(
            _log,
            current =>
            {
                var others = current.FavoriteModelIds.Where(other => other != id);

                return current with { FavoriteModelIds = favorite ? [.. others, id] : [.. others] };
            },
            favorite ? $"{model.Name} is a favorite" : $"{model.Name} is no longer a favorite");
        RaiseChanged();
    }

    public Task<ModelFilters> GetFiltersAsync() => Task.Run(() =>
    {
        var current = _settings.Load();
        var hardware = Enum.TryParse<HardwareFilter>(current.ModelsHardware, out var parsed) ? parsed : HardwareFilter.All;

        return new ModelFilters(current.ModelsLanguage, hardware);
    });

    public Task SetFiltersAsync(ModelFilters filters) => _settings.SaveAsync(
        _log,
        current => current with
        {
            ModelsLanguage = filters.Language,
            ModelsHardware = filters.Hardware == HardwareFilter.All ? null : filters.Hardware.ToString(),
        },
        $"Models filtered by {(filters.Language is null ? "all languages" : LanguageName.Of(filters.Language))} and {filters.Hardware} hardware");

    public Task<ModelSort> GetSortAsync() => Task.Run(() =>
    {
        var current = _settings.Load();

        return Enum.TryParse<ModelSortColumn>(current.ModelsSortColumn, out var column)
            ? new ModelSort(column, current.ModelsSortDescending ?? true)
            : new ModelSort(ModelSortColumn.Status, true);
    });

    public Task SetSortAsync(ModelSort sort) => _settings.SaveAsync(
        _log,
        current => current with
        {
            ModelsSortColumn = sort.Column.ToString(),
            ModelsSortDescending = sort.Descending,
        },
        $"Models sorted by {sort.Column}, {(sort.Descending ? "descending" : "ascending")}");

    private IReadOnlyList<ModelState> GetModels()
    {
        Dictionary<string, long> downloading;
        Dictionary<string, string> errors;
        lock (_lock)
        {
            downloading = _downloads.ToDictionary(pair => pair.Key, pair => pair.Value.DownloadedBytes);
            errors = new Dictionary<string, string>(_errors);
        }

        var current = _settings.Load();

        return _catalog.Models
            .Select(model => ToState(model, current, downloading, errors))
            .ToList();
    }

    // A model that loaded on the GPU for the first time gets its badge.
    private void OnSettingsChanged(AppSettings current)
    {
        lock (_lock)
        {
            if (current.GpuModelIds.SequenceEqual(_gpuModelIds))
            {
                return;
            }

            _gpuModelIds = current.GpuModelIds;
        }

        RaiseChanged();
    }

    private async Task RunDownloadAsync(ModelInfo model, RunningDownload download)
    {
        try
        {
            if (_store.IsDownloaded(model))
            {
                return;
            }

            download.DownloadedBytes = _store.GetPartialSize(model);
            RememberDownloading(model.Id, true);
            _log.Write($"Downloading {model.Name}");
            RaiseChanged();

            var progress = new SyncProgress(p => OnProgress(model.Id, download, p));
            await _downloader.DownloadAsync(model, progress, download.Cancellation.Token).ConfigureAwait(false);
            _log.Write($"Downloaded {model.Name}");
            ActivateIfNoneActive(model);
        }
        catch (OperationCanceledException)
        {
            _log.Write($"Cancelled the download of {model.Name}");
        }
        catch (Exception ex)
        {
            _log.Write($"Download of {model.Name} failed: {ex.Message}");
            SetError(model.Id, Describe(ex));
        }
        finally
        {
            lock (_lock)
            {
                if (IsCurrent(model.Id, download))
                {
                    _downloads.Remove(model.Id);
                }
            }

            RememberDownloading(model.Id, false);

            if (download.DeleteWhenDone)
            {
                DeleteFiles(model);
            }

            RaiseChanged();
        }
    }

    private ModelState ToState(
        ModelInfo model,
        AppSettings current,
        Dictionary<string, long> downloading,
        Dictionary<string, string> errors)
    {
        var (status, downloadedBytes) =
            downloading.TryGetValue(model.Id, out var bytes) ? (ModelStatus.Downloading, bytes)
            : !_store.IsDownloaded(model) ? (ModelStatus.NotDownloaded, _store.GetPartialSize(model))
            : model.Id == current.ActiveModelId ? (ModelStatus.Active, model.SizeBytes)
            : (ModelStatus.Downloaded, model.SizeBytes);

        return new ModelState(
            model.Id,
            model.Name,
            model.Description,
            model.SizeBytes,
            status,
            downloadedBytes,
            errors.GetValueOrDefault(model.Id),
            model.SpeedScore,
            model.AccuracyScore,
            model.Languages,
            current.GpuModelIds.Contains(model.Id),
            current.FavoriteModelIds.Contains(model.Id),
            model.RunsOnGpu);
    }

    private void OnProgress(string id, RunningDownload download, DownloadProgress progress)
    {
        lock (_lock)
        {
            download.DownloadedBytes = progress.DownloadedBytes;

            if (!IsCurrent(id, download) || Stopwatch.GetElapsedTime(download.LastRaisedAt) < _progressInterval)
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
        var updated = _settings.Update(current =>
            _catalog.FindDownloaded(_store, current.ActiveModelId) is not null
                ? current
                : current with { ActiveModelId = model.Id });

        if (updated.ActiveModelId == model.Id)
        {
            LogActive(model);
        }
    }

    private void DeleteFiles(ModelInfo model)
    {
        try
        {
            _store.Delete(model);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Write($"Could not delete {model.Name}: {ex.Message}");
            SetError(model.Id, Strings.Models_FileInUse);
            return;
        }

        _log.Write($"Deleted {model.Name}");
        SetError(model.Id, null);

        _settings.Update(current =>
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
        _catalog.Find(id)
        ?? throw new ArgumentException($"Unknown model '{id}'.", nameof(id));

    private static string Describe(Exception ex) => ex switch
    {
        ModelChecksumException => Strings.Models_DownloadCorrupted,
        HttpRequestException or IOException => Strings.Models_DownloadFailed,
        _ => ex.Message,
    };

    // Called under _lock.
    private bool IsCurrent(string id, RunningDownload download) =>
        _downloads.TryGetValue(id, out var current) && current == download;

    private void SetError(string id, string? error)
    {
        lock (_lock)
        {
            if (error is null)
            {
                _errors.Remove(id);
            }
            else
            {
                _errors[id] = error;
            }
        }
    }

    // Kept in settings so a download the app closed during resumes on the next start.
    private void RememberDownloading(string id, bool downloading) =>
        _settings.Update(current =>
            current.DownloadingModelIds.Contains(id) == downloading ? current
            : current with
            {
                DownloadingModelIds = downloading
                    ? [.. current.DownloadingModelIds, id]
                    : [.. current.DownloadingModelIds.Where(other => other != id)],
            });

    private void LogActive(ModelInfo model) => _log.Write($"{model.Name} is now the active model");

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
