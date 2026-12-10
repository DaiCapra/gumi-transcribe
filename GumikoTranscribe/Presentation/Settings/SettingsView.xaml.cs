namespace GumikoTranscribe.Presentation.Settings;

public partial class SettingsView : LoadingView
{
    public SettingsView()
    {
        InitializeComponent();
    }

    private void OnMicrophonesOpened(object? sender, EventArgs e) =>
        (DataContext as SettingsViewModel)?.RefreshMicrophonesCommand.Execute(null);
}
