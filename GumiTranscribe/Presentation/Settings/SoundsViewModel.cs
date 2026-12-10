using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumiTranscribe.Controllers;

namespace GumiTranscribe.Presentation.Settings;

/// <summary>The sounds played when recording starts and stops. Each change is saved at once.</summary>
public sealed partial class SoundsViewModel : LoadableViewModel
{
    private readonly ISoundsController _controller;
    private readonly IDialogs _dialogs;

    /// <summary>Waits for the slider to rest before playing a sample, so dragging doesn't play one per step.</summary>
    private static readonly TimeSpan _previewDelay = TimeSpan.FromMilliseconds(300);

    private CancellationTokenSource? _preview;

    public SoundsViewModel(ISoundsController controller, IDialogs dialogs)
    {
        _controller = controller;
        _dialogs = dialogs;

        _controller.Changed += OnChanged;
    }

    [ObservableProperty]
    public partial bool Enabled { get; set; }

    /// <summary>How loud the sounds play, from 0 to 100.</summary>
    [ObservableProperty]
    public partial int Volume { get; set; } = 50;

    /// <summary>The chosen start sound's file name, or empty for the app's own sound.</summary>
    [ObservableProperty]
    public partial string StartFileName { get; private set; } = "";

    [ObservableProperty]
    public partial bool HasStartFile { get; private set; }

    /// <summary>The chosen stop sound's file name, or empty for the app's own sound.</summary>
    [ObservableProperty]
    public partial string StopFileName { get; private set; } = "";

    [ObservableProperty]
    public partial bool HasStopFile { get; private set; }

    /// <summary>Why the last file chosen wasn't used, or null.</summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    protected override Task LoadContentAsync() => RefreshAsync();

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    async partial void OnEnabledChanged(bool value) => await SaveUnlessShowingAsync(() => _controller.SetEnabledAsync(value));

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    async partial void OnVolumeChanged(int value) => await SaveUnlessShowingAsync(async () =>
    {
        await _controller.SetVolumeAsync(value);
        await PreviewAsync();
    });

    /// <summary>Plays the start sound once the volume has stopped changing, so it can be heard at the new level.</summary>
    private async Task PreviewAsync()
    {
        _preview?.Cancel();
        _preview = new CancellationTokenSource();
        var token = _preview.Token;

        try
        {
            await Task.Delay(_previewDelay, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await _controller.PlayAsync(SoundCue.Start);
    }

    [RelayCommand]
    private Task Play(SoundCue cue) => _controller.PlayAsync(cue);

    /// <summary>Asks for a WAV file, then uses it if it can be played.</summary>
    [RelayCommand]
    private async Task Choose(SoundCue cue)
    {
        var file = _dialogs.PickSoundFile();

        if (file is null)
        {
            return;
        }

        Error = await _controller.SetFileAsync(cue, file) ? null : Strings.Sounds_Invalid;

        if (Error is null)
        {
            await RefreshAsync();
            await _controller.PlayAsync(cue);
        }
    }

    [RelayCommand]
    private async Task UseDefault(SoundCue cue)
    {
        Error = null;
        await _controller.SetFileAsync(cue, null);
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        var state = await _controller.GetAsync();

        ShowSaved(() =>
        {
            Enabled = state.Enabled;
            Volume = state.Volume;
            StartFileName = NameOf(state.StartFile);
            HasStartFile = state.StartFile is not null;
            StopFileName = NameOf(state.StopFile);
            HasStopFile = state.StopFile is not null;
        });
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        if (IsLoaded)
        {
            OnUiThread(() => _ = RefreshAsync());
        }
    }

    private static string NameOf(string? file) => file is null ? "" : Path.GetFileName(file);
}
