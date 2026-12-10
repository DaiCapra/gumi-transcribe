using System.IO;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

/// <summary>
/// Files some tests need but the repo doesn't hold: the Tiny model (download it on the Models tab) and a FLEURS
/// clip (run the benchmark tool once). Tests that need them are skipped when they're missing.
/// </summary>
public static class LocalFiles
{
    public static string TinyModel { get; } = Path.Combine(AppPaths.Default.ModelsFolder, "ggml-tiny.bin");

    /// <summary>"However, due to the slow communication channels, styles in the west could lag behind by 25 to 30 year."</summary>
    public static string Clip { get; } = Path.Combine(
        AppPaths.Default.Root, "benchmark", "fleurs-en_us", "audio", "test", "1003119935936341070.wav");

    public static string? MissingReason() =>
        !File.Exists(TinyModel) ? $"Needs {TinyModel}."
        : !File.Exists(Clip) ? $"Needs {Clip}."
        : null;
}

/// <summary>A test that runs the Tiny model on a real clip.</summary>
public sealed class LocalModelFactAttribute : FactAttribute
{
    public LocalModelFactAttribute()
    {
        Skip = LocalFiles.MissingReason();
    }
}

/// <summary>A test that runs the Tiny model on a GPU.</summary>
public sealed class GpuFactAttribute : FactAttribute
{
    public GpuFactAttribute()
    {
        TranscribeCppTranscriber.Initialize(allowGpu: true);

        Skip = LocalFiles.MissingReason()
            ?? (TranscribeNative.BackendAvailable(TranscribeNative.BackendRequest.Vulkan) ? null : "Needs a Vulkan GPU.");
    }
}
