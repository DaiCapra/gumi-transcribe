using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class ModelBenchmarksTests
{
    [Fact]
    public void Reads_Embedded_File()
    {
        var exception = Record.Exception(ModelBenchmarks.FromEmbeddedFile);

        Assert.Null(exception);
    }

    [Fact]
    public void Finds_Model()
    {
        var result = new ModelBenchmark("abc", 5, 10, new DateOnly(2026, 12, 10));
        var benchmarks = new ModelBenchmarks(new BenchmarkResults { Models = { ["tiny"] = result } });

        Assert.Equal(result, benchmarks.Find("tiny"));
    }

    [Fact]
    public void Missing_Model_Is_Null()
    {
        Assert.Null(new ModelBenchmarks(new BenchmarkResults()).Find("tiny"));
    }
}
