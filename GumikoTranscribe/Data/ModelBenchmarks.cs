using System.IO;
using System.Text.Json;

namespace GumikoTranscribe.Data;

public sealed class ModelBenchmarks(BenchmarkResults results) : IModelBenchmarks
{
    private const string ResourceName = "benchmarks.json";

    public ModelBenchmark? Find(string modelId) => results.Models.GetValueOrDefault(modelId);

    /// <summary>Reads the benchmarks.json embedded in the app.</summary>
    public static ModelBenchmarks FromEmbeddedFile()
    {
        using var stream = typeof(ModelBenchmarks).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded {ResourceName} is missing.");

        return new ModelBenchmarks(
            JsonSerializer.Deserialize<BenchmarkResults>(stream, BenchmarkResults.JsonOptions) ?? new());
    }
}
