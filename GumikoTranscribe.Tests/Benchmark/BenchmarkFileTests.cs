using GumikoTranscribe.Benchmark;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Benchmark;

public class BenchmarkFileTests
{
    private static readonly BenchmarkDataset _dataset = new("FLEURS", ["1", "2"], 20);
    private static readonly BenchmarkMachine _machine = new("CPU", 8, "Windows");

    [Fact]
    public void Merges_New_Model()
    {
        var merged = Merge(Existing(("tiny", 10)), ("base", 8));

        Assert.Equal(["base", "tiny"], merged.Models.Keys);
    }

    [Fact]
    public void Replaces_Same_Model()
    {
        var merged = Merge(Existing(("tiny", 10)), ("tiny", 12));

        Assert.Equal(12, merged.Models["tiny"].WordErrorRate);
    }

    [Fact]
    public void Drops_Other_Clips()
    {
        var existing = Existing(("tiny", 10)) with { Dataset = new BenchmarkDataset("FLEURS", ["9"], 5) };

        var merged = BenchmarkFile.Merge(existing, _dataset, _machine, Results(("base", 8)), out var dropped);

        Assert.Equal(["base"], merged.Models.Keys);
        Assert.Equal(["tiny"], dropped);
    }

    [Fact]
    public void Round_Trips_Json()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var results = Existing(("tiny", 10));

        try
        {
            BenchmarkFile.Write(path, results);

            Assert.Equal(results.Models["tiny"], BenchmarkFile.Read(path).Models["tiny"]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Missing_File_Is_Empty()
    {
        Assert.Empty(BenchmarkFile.Read(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).Models);
    }

    private static BenchmarkResults Merge(BenchmarkResults existing, params (string Id, double Wer)[] measured) =>
        BenchmarkFile.Merge(existing, _dataset, _machine, Results(measured), out _);

    private static BenchmarkResults Existing(params (string Id, double Wer)[] models) =>
        new() { Dataset = _dataset, Machine = _machine, Models = Results(models) };

    private static Dictionary<string, ModelBenchmark> Results(params (string Id, double Wer)[] models) =>
        models.ToDictionary(m => m.Id, m => new ModelBenchmark("abc", m.Wer, 5, new DateOnly(2026, 12, 10)));
}
