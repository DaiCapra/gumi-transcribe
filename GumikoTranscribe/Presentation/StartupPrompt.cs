using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation;

/// <summary>Asks once, on the first run after installing, whether the app should start with Windows.</summary>
public sealed class StartupPrompt
{
    private readonly ISettingsController _settings;
    private readonly IDialogs _dialogs;

    public StartupPrompt(ISettingsController settings, IDialogs dialogs)
    {
        _settings = settings;
        _dialogs = dialogs;
    }

    public Task AskAsync()
    {
        var start = _dialogs.Confirm(
            Strings.StartupPrompt_Message,
            Strings.Settings_StartWithWindows,
            Strings.StartupPrompt_Decline);

        return _settings.SetStartWithWindowsAsync(start);
    }
}
