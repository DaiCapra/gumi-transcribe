using System.Windows.Input;

namespace ParrotStt.Presentation.Settings;

public partial class SettingsView : LoadingView
{
    public SettingsView()
    {
        InitializeComponent();
    }

    private void OnRepositoryLostFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        ((SettingsViewModel)DataContext).SaveCommand.Execute(null);
}
