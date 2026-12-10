using System.Diagnostics;
using System.IO;
using System.Windows;

namespace GumiTranscribe.Presentation.About;

public sealed record Credit(string Name, string Role, string Url);

public partial class AboutView
{
    private static readonly Credit[] _credits =
    [
        new("Handy", "Model list, scores and the idea, by CJ Pais", "https://github.com/cjpais/Handy"),
        new("transcribe.cpp", "Speech engine", "https://github.com/handy-computer/transcribe.cpp"),
        new("ggml", "Tensor library", "https://github.com/ggml-org/ggml"),
        new("Silero VAD", "Voice activity detection", "https://github.com/snakers4/silero-vad"),
        new("NAudio", "Microphone recording", "https://github.com/naudio/NAudio"),
        new(".NET Community Toolkit", "MVVM", "https://github.com/CommunityToolkit/dotnet"),
        new("Fluent Emoji", "App icon, by Microsoft", "https://github.com/microsoft/fluentui-emoji"),
    ];

    private static readonly Credit[] _models =
    [
        new("Whisper", "OpenAI", "https://github.com/openai/whisper"),
        new("Parakeet and Canary", "NVIDIA", "https://huggingface.co/nvidia"),
        new("Cohere Transcribe", "Cohere", "https://huggingface.co/CohereLabs"),
        new("Qwen3-ASR", "Qwen team, Alibaba Cloud", "https://huggingface.co/Qwen"),
    ];

    public AboutView()
    {
        InitializeComponent();
        CreditsList.ItemsSource = _credits;
        ModelsList.ItemsSource = _models;
    }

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
