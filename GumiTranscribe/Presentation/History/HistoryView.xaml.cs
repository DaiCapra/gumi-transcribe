using System.Windows;
using System.Windows.Input;

namespace GumiTranscribe.Presentation.History;

public partial class HistoryView
{
    private bool _holding;

    public HistoryView()
    {
        InitializeComponent();
    }

    private HistoryViewModel ViewModel => (HistoryViewModel)DataContext;

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    private async void OnHoldDown(object sender, MouseButtonEventArgs e)
    {
        // Capture the mouse so letting go outside the button still ends the recording.
        _holding = HoldButton.CaptureMouse();
        e.Handled = true;
        await ViewModel.PressAsync();
    }

    private void OnHoldUp(object sender, MouseButtonEventArgs e)
    {
        HoldButton.ReleaseMouseCapture();
        e.Handled = true;
    }

    // async void is safe here: a failure reaches the app's UI-thread error handler, which logs it.
    private async void OnHoldCaptureLost(object sender, MouseEventArgs e)
    {
        if (!_holding)
        {
            return;
        }

        _holding = false;
        await ViewModel.ReleaseAsync();
    }
}
