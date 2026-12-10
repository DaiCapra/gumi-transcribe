using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.Update;

/// <summary>
/// The button in the window's header that appears when a new version is out, and the About page's
/// Check for updates button.
/// </summary>
public sealed partial class UpdateViewModel : ObservableObject
{
    private readonly IUpdateController _controller;
    private readonly UiThread _ui = new();
    private UpdateCheck? _lastCheck;

    public UpdateViewModel(IUpdateController controller)
    {
        _controller = controller;
        _controller.Changed += () => _ui.Run(Show);
        Translator.Instance.LanguageChanged += (_, _) =>
        {
            Show();
            ShowCheck();
        };
        Show();
        ShowCheck();
    }

    /// <summary>The running version, such as "1.2.0".</summary>
    public string CurrentVersion => _controller.CurrentVersion;

    /// <summary>Raised once the update is downloaded; the app exits so the updater can install it.</summary>
    public event Action? RestartRequested;

    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    [ObservableProperty]
    public partial string Text { get; private set; } = "";

    [ObservableProperty]
    public partial string? ToolTip { get; private set; }

    /// <summary>What the last check from the About page found, or why it can't check.</summary>
    [ObservableProperty]
    public partial string? CheckResult { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand))]
    public partial bool IsChecking { get; private set; }

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync()
    {
        IsChecking = true;
        CheckResult = Strings.Update_Checking;

        try
        {
            _lastCheck = await _controller.CheckAsync();
        }
        finally
        {
            IsChecking = false;
        }

        ShowCheck();
    }

    private bool CanCheck() =>
        _controller.CanUpdate && !IsChecking && _controller.State.Status != UpdateStatus.Downloading;

    [RelayCommand(CanExecute = nameof(CanUpdate))]
    private async Task UpdateAsync()
    {
        if (await _controller.UpdateAsync())
        {
            RestartRequested?.Invoke();
        }
    }

    private bool CanUpdate() => _controller.State.Status != UpdateStatus.Downloading;

    private void Show()
    {
        var state = _controller.State;

        IsVisible = state.Status != UpdateStatus.UpToDate;
        ToolTip = state.Version is null ? null : string.Format(Strings.Update_ToolTip, state.Version);
        Text = state.Status switch
        {
            UpdateStatus.Downloading => string.Format(Strings.Update_Downloading, state.Percent),
            UpdateStatus.Failed => Strings.Update_Retry,
            _ => string.Format(Strings.Update_Button, state.Version),
        };
        UpdateCommand.NotifyCanExecuteChanged();
        CheckCommand.NotifyCanExecuteChanged();
    }

    private void ShowCheck()
    {
        if (IsChecking)
        {
            return;
        }

        var version = _controller.State.Version;

        CheckResult = !_controller.CanUpdate
            ? Strings.Update_NotInstalled
            : _lastCheck switch
            {
                UpdateCheck.UpToDate => Strings.Update_Latest,
                UpdateCheck.Available => string.Format(Strings.Update_Available, version),
                UpdateCheck.Failed => Strings.Update_CheckFailed,
                _ => null,
            };
    }
}
