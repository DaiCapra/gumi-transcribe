using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GumiTranscribe.Controllers;

namespace GumiTranscribe.Presentation.Update;

/// <summary>The button in the window's header that appears when a new version is out.</summary>
public sealed partial class UpdateViewModel : ObservableObject
{
    private readonly IUpdateController _controller;
    private readonly UiThread _ui = new();

    public UpdateViewModel(IUpdateController controller)
    {
        _controller = controller;
        _controller.Changed += () => _ui.Run(Show);
        Translator.Instance.LanguageChanged += (_, _) => Show();
        Show();
    }

    /// <summary>The running version, such as "1.2.0", or null when it wasn't installed with the setup.</summary>
    public string? CurrentVersion => _controller.CurrentVersion;

    /// <summary>Raised once the update is downloaded; the app exits so the updater can install it.</summary>
    public event Action? RestartRequested;

    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    [ObservableProperty]
    public partial string Text { get; private set; } = "";

    [ObservableProperty]
    public partial string? ToolTip { get; private set; }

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
    }
}
