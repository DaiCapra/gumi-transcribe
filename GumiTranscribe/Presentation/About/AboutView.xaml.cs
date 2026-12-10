using System.Diagnostics;
using System.IO;
using System.Windows;
using GumiTranscribe.Controllers;

namespace GumiTranscribe.Presentation.About;

public sealed record Credit(string Name, string Role, string Url);

public partial class AboutView
{
    private static readonly Credit[] _credits =
    [
        new("Handy", Strings.About_Handy, "https://github.com/cjpais/Handy"),
        new("transcribe.cpp", Strings.About_SpeechEngine, "https://github.com/handy-computer/transcribe.cpp"),
        new("ggml", Strings.About_TensorLibrary, "https://github.com/ggml-org/ggml"),
        new("Silero VAD", Strings.About_VoiceActivity, "https://github.com/snakers4/silero-vad"),
        new("NAudio", Strings.About_Recording, "https://github.com/naudio/NAudio"),
        new(".NET Community Toolkit", "MVVM", "https://github.com/CommunityToolkit/dotnet"),
        new("Fluent Emoji", Strings.About_AppIcon, "https://github.com/microsoft/fluentui-emoji"),
    ];

    public AboutView()
    {
        InitializeComponent();
        CreditsList.ItemsSource = _credits;
    }

    /// <summary>Lists each model family with its maker and license.</summary>
    public void ShowModels(IEnumerable<ModelCredit> models) =>
        ModelsList.ItemsSource = models
            .Select(m => new Credit(m.Family, $"{m.Author} · {m.License}", m.Url))
            .ToList();

    private void OnCreditClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Credit credit })
        {
            Open(credit.Url);
        }
    }

    private void OnNoticesClick(object sender, RoutedEventArgs e) =>
        Open(Path.Combine(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES.md"));

    private static void Open(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
}
