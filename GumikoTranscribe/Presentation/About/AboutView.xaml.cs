using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation.About;

public sealed record Credit(string Name, string Role, string Url);

public partial class AboutView
{
    private string _version = "";

    public AboutView()
    {
        InitializeComponent();
        CreditsList.ItemsSource = Credits();
        CopyrightText.Text = typeof(AboutView).Assembly
            .GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? "";
        Translator.Instance.LanguageChanged += (_, _) =>
        {
            CreditsList.ItemsSource = Credits();
            ShowVersion(_version);
        };
    }

    private static Credit[] Credits() =>
    [
        new("Handy", Strings.About_Handy, "https://github.com/cjpais/Handy"),
        new("transcribe.cpp", Strings.About_SpeechEngine, "https://github.com/handy-computer/transcribe.cpp"),
        new("ggml", Strings.About_TensorLibrary, "https://github.com/ggml-org/ggml"),
        new("Silero VAD", Strings.About_VoiceActivity, "https://github.com/snakers4/silero-vad"),
        new("NAudio", Strings.About_Recording, "https://github.com/naudio/NAudio"),
        new(".NET Community Toolkit", "MVVM", "https://github.com/CommunityToolkit/dotnet"),
        new("Fluent Emoji", Strings.About_AppIcon, "https://github.com/microsoft/fluentui-emoji"),
    ];

    /// <summary>Lists each model family with its maker and license.</summary>
    public void ShowModels(IEnumerable<ModelCredit> models) =>
        ModelsList.ItemsSource = models
            .Select(m => new Credit(m.Family, $"{m.Author} · {m.License}", m.Url))
            .ToList();

    /// <summary>Shows the running version under the tagline.</summary>
    public void ShowVersion(string version)
    {
        _version = version;
        VersionText.Text = string.Format(Strings.About_Version, version);
    }

    private void OnCreditClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Credit credit })
        {
            Open(credit.Url);
        }
    }

    private void OnLicenseClick(object sender, RoutedEventArgs e) =>
        Open(Path.Combine(AppContext.BaseDirectory, "LICENSE.txt"));

    private void OnNoticesClick(object sender, RoutedEventArgs e) =>
        Open(Path.Combine(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES.md"));

    private static void Open(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
}
