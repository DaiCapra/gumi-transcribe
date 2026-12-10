namespace GumikoTranscribe.Data;

/// <summary>Measured speed and accuracy of the catalog models, from the benchmarks.json shipped with the app.</summary>
public interface IModelBenchmarks
{
    /// <summary>The model's measured result, or null when it has not been measured.</summary>
    ModelBenchmark? Find(string modelId);
}
