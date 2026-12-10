using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumiTranscribe.Controllers;

namespace GumiTranscribe.Presentation.HotKey;

public sealed partial class HotKeyViewModel : LoadableViewModel
{
    private readonly IHotKeyController _controller;
    private Shortcut? _pending;
    private Shortcut? _shown;
    private bool _loadingConsume;

    public HotKeyViewModel(IHotKeyController controller)
    {
        _controller = controller;
    }

    /// <summary>What the shortcut box shows: the combination being typed, or the saved one.</summary>
    [ObservableProperty]
    public partial string BoxText { get; private set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>Keep the key press from other apps. Saved as soon as it changes.</summary>
    [ObservableProperty]
    public partial bool Consume { get; set; } = true;

    protected override async Task LoadContentAsync()
    {
        _loadingConsume = true;
        Consume = await _controller.GetConsumeAsync();
        _loadingConsume = false;
        Show(await _controller.GetCurrentAsync());
    }

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    async partial void OnConsumeChanged(bool value)
    {
        if (_loadingConsume || !IsLoaded)
        {
            return;
        }

        await _controller.SetConsumeAsync(value);
    }

    /// <summary>
    /// The shortcut box got focus: stop the hotkey so pressing it is recorded instead of starting a recording,
    /// and empty the box so it prompts for a combination.
    /// </summary>
    public void BeginCapture()
    {
        _controller.Pause();
        _pending = null;
        Error = null;
        BoxText = "";
    }

    /// <summary>The shortcut box lost focus. A half-typed or invalid combination is dropped and the saved one shown again.</summary>
    public void EndCapture()
    {
        _controller.Resume();

        if (_shown is not null)
        {
            Show(_shown);
            Error = null;
        }
    }

    /// <summary>
    /// Keys pressed in the shortcut box. A full, valid combination is saved at once; a null key means
    /// only modifiers are down so far, and an invalid one shows why without saving.
    /// Returns whether a new shortcut was saved.
    /// </summary>
    public async Task<bool> CaptureAsync(ShortcutModifiers modifiers, int? virtualKey)
    {
        Error = null;

        if (virtualKey is null)
        {
            _pending = null;
            BoxText = new Shortcut(modifiers, 0).Display;
            return false;
        }

        return await SaveAsync(new Shortcut(modifiers, virtualKey.Value));
    }

    [RelayCommand]
    private Task Reset() => SaveAsync(_controller.Default);

    private async Task<bool> SaveAsync(Shortcut shortcut)
    {
        _pending = shortcut;
        BoxText = shortcut.Display;

        if (await _controller.TrySetAsync(shortcut))
        {
            Show(shortcut);
            return true;
        }

        Error = shortcut.Problem;
        return false;
    }

    private void Show(Shortcut shortcut)
    {
        _pending = null;
        _shown = shortcut;
        BoxText = shortcut.Display;
    }

}
