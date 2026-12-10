using System.Text.Json;

namespace GumikoTranscribe.Data;

/// <summary>
/// The contents of benchmarks.json: measured speed and accuracy per model id. Written by the
/// GumikoTranscribe.Benchmark tool and shipped inside the app.
/// </summary>
public sealed record BenchmarkResults
{
    public BenchmarkDataset? Dataset { get; init; }

    public BenchmarkMachine? Machine { get; init; }

    public Dictionary<string, ModelBenchmark> Models { get; init; } = [];

    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web) { WriteIndented = true };
}

/// <summary>The clips every model was measured on.</summary>
public sealed record BenchmarkDataset(string Name, IReadOnlyList<string> ClipIds, double AudioSeconds);

/// <param name="Threads">CPU threads Whisper was given.</param>
public sealed record BenchmarkMachine(string Cpu, int Threads, string Os);

/// <param name="Sha256">The model file that was measured.</param>
/// <param name="WordErrorRate">Percent of reference words wrong, missing or added. Lower is better.</param>
/// <param name="RealTimeFactor">Seconds of audio transcribed per second of processing. Higher is faster.</param>
/// <param name="RunsOnGpu">
/// True when it loaded on the GPU, false when it fell back to the CPU, null when the benchmark machine had no GPU.
/// </param>
public sealed record ModelBenchmark(
    string Sha256,
    double WordErrorRate,
    double RealTimeFactor,
    DateOnly Measured,
    bool? RunsOnGpu = null);
