using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;

namespace GumikoTranscribe.Presentation.Controls;

/// <summary>A small themed window that asks a yes or no question over the main window.</summary>
public partial class ConfirmDialog : Window
{
    public ConfirmDialog(string message, string confirm, string? cancel = null)
    {
        InitializeComponent();

        MessageText.Text = message;
        ConfirmButton.Content = confirm;

        if (cancel is not null)
        {
            CancelButton.Content = cancel;
        }

        AutomationProperties.SetHelpText(this, message);
        Loaded += (_, _) => CancelButton.Focus();
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();
}
