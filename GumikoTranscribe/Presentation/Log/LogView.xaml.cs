using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.Log;

public partial class LogView : LoadingView
{
    private bool _followNewLines = true;

    public LogView()
    {
        InitializeComponent();
        DataContextChanged += OnLogChanged;
    }

    private void OnLogChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is LogViewModel previous)
        {
            previous.TextUpdated -= UpdateText;
        }

        LogText.Clear();
        if (e.NewValue is LogViewModel log)
        {
            LogText.AppendText(log.GetAllText());
            log.TextUpdated += UpdateText;
        }
    }

    private void UpdateText(int removedLength, string appended)
    {
        var start = LogText.SelectionStart;
        var end = start + LogText.SelectionLength;
        using (LogText.DeclareChangeBlock())
        {
            if (removedLength > 0)
            {
                LogText.Select(0, removedLength);
                LogText.SelectedText = string.Empty;
            }

            LogText.AppendText(appended);
            var newStart = Math.Max(0, start - removedLength);
            var newEnd = Math.Max(0, end - removedLength);
            if (LogText.SelectionStart != newStart || LogText.SelectionLength != newEnd - newStart)
            {
                LogText.Select(newStart, newEnd - newStart);
            }
        }

        Translator.Bind(CopyButton, ContentProperty, nameof(Strings.Log_CopyAll));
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
            Translator.Bind(CopyButton, ContentProperty, nameof(Strings.Log_Copied));
        }
        catch (COMException)
        {
            // Another program is holding the clipboard open.
            Translator.Bind(CopyButton, ContentProperty, nameof(Strings.Log_CopyFailed));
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

        if (_followNewLines && LogText.SelectionLength == 0)
        {
            viewer.ScrollToEnd();
        }
    }
}
