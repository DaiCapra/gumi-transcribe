using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

public sealed class UpdateController : IUpdateController, IDisposable
{
    /// <summary>How often a running app looks again, so one left in the tray for days still finds new versions.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    private readonly IAppUpdater _updater;
    private readonly IAppLog _log;
    private readonly TimeProvider _time;
    private readonly CancellationTokenSource _stop = new();

    public UpdateController(IAppUpdater updater, IAppLog log, TimeProvider? time = null)
    {
        _updater = updater;
        _log = log;
        _time = time ?? TimeProvider.System;
    }

    public event Action? Changed;

    public string CurrentVersion => _updater.CurrentVersion;

    public UpdateState State { get; private set; } = new(UpdateStatus.UpToDate);

    public bool CanUpdate => _updater.IsInstalled;

    public void StartChecking() => _ = CheckRegularlyAsync(_stop.Token);

    public async Task<UpdateCheck> CheckAsync()
    {
        if (!_updater.IsInstalled)
        {
            _log.Write("Not checking for updates: this copy was not installed with the setup");
            return UpdateCheck.NotInstalled;
        }

        // A check mid-download would replace the version being downloaded.
        if (State.Status == UpdateStatus.Downloading)
        {
            return UpdateCheck.Busy;
        }

        try
        {
            var version = await _updater.CheckAsync();

            if (version is null)
            {
                _log.Write($"Gumiko Transcribe {_updater.CurrentVersion} is up to date");
                return UpdateCheck.UpToDate;
            }

            _log.Write($"Gumiko Transcribe {version} is available");
            Set(new UpdateState(UpdateStatus.Available, version));
            return UpdateCheck.Available;
        }
        catch (Exception ex)
        {
            _log.Write($"Could not check for updates: {ex.Message}");
            return UpdateCheck.Failed;
        }
    }

    public async Task<bool> UpdateAsync()
    {
        if (State.Status is not (UpdateStatus.Available or UpdateStatus.Failed))
        {
            return false;
        }

        var version = State.Version;
        Set(new UpdateState(UpdateStatus.Downloading, version));

        try
        {
            await _updater.DownloadAsync(percent => Set(new UpdateState(UpdateStatus.Downloading, version, percent)));
            _updater.InstallOnExit();
            _log.Write($"Restarting to install Gumiko Transcribe {version}");

            return true;
        }
        catch (Exception ex)
        {
            _log.Write($"Could not update: {ex.Message}");
            Set(new UpdateState(UpdateStatus.Failed, version));

            return false;
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    private async Task CheckRegularlyAsync(CancellationToken stop)
    {
        await CheckAsync();

        if (!_updater.IsInstalled)
        {
            return;
        }

        using var timer = new PeriodicTimer(CheckInterval, _time);

        try
        {
            while (await timer.WaitForNextTickAsync(stop))
            {
                await CheckAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // The app is closing.
        }
    }

    private void Set(UpdateState state)
    {
        State = state;
        Changed?.Invoke();
    }
}
