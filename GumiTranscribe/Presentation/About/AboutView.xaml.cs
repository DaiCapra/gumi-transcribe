using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Navigation;

namespace GumiTranscribe.Presentation.About;

public partial class AboutView
{
    public AboutView()
    {
        InitializeComponent();
    }

    private void OnRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Open(e.Uri.AbsoluteUri);
        e.Handled = true;
    }

    private void OnNoticesClick(object sender, RoutedEventArgs e) =>
        Open(Path.Combine(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES.md"));

    private static void Open(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
}
