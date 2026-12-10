using System.Text.Json;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Benchmark;

public static class BenchmarkFile
{
    /// <summary>The file's results, or empty results when it does not exist yet.</summary>
    public static BenchmarkResults Read(string path) =>
        File.Exists(path)
            ? JsonSerializer.Deserialize<BenchmarkResults>(File.ReadAllText(path), BenchmarkResults.JsonOptions) ?? new()
            : new();

    public static void Write(string path, BenchmarkResults results) =>
        File.WriteAllText(path, JsonSerializer.Serialize(results, BenchmarkResults.JsonOptions) + Environment.NewLine);

    /// <summary>
    /// Adds or replaces the measured models. Results measured on other clips cannot be compared,
    /// so they are dropped; <paramref name="dropped"/> names them.
    /// </summary>
    public static BenchmarkResults Merge(
        BenchmarkResults existing,
        BenchmarkDataset dataset,
        BenchmarkMachine machine,
        IReadOnlyDictionary<string, ModelBenchmark> measured,
        out IReadOnlyList<string> dropped)
    {
        var sameClips = existing.Dataset is not null && existing.Dataset.ClipIds.SequenceEqual(dataset.ClipIds);
        var models = sameClips ? new Dictionary<string, ModelBenchmark>(existing.Models) : [];

        dropped = sameClips ? [] : existing.Models.Keys.Except(measured.Keys).ToList();

        foreach (var (id, result) in measured)
        {
            models[id] = result;
        }

        // Sorted by id, so re-running a model gives a small, stable diff.
        return new BenchmarkResults
        {
            Dataset = dataset,
            Machine = machine,
            Models = models.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToDictionary(),
        };
    }
}
