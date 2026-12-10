using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;

namespace GumiTranscribe.Presentation.Log;

public partial class LogView : LoadingView
{
    private bool _followNewLines = true;

    public LogView()
    {
        InitializeComponent();
    }

    private void OnCopyAllClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not LogViewModel log)
        {
            return;
        }

        try
        {
            Clipboard.SetDataObject(log.GetAllText(), copy: true);
            CopyButton.Content = "Copied";
        }
        catch (COMException)
        {
            // Another program is holding the clipboard open.
            CopyButton.Content = "Copy failed";
        }
    }

    // Keeps the newest line in view, unless the user has scrolled up to read older lines.
    private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is not ScrollViewer viewer)
        {
            return;
        }

        if (e.ExtentHeightChange == 0)
        {
            _followNewLines = viewer.VerticalOffset >= viewer.ScrollableHeight - 1;
            return;
        }

        CopyButton.Content = "Copy all";

        if (_followNewLines)
        {
            viewer.ScrollToEnd();
        }
    }
}
