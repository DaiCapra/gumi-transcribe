using NSubstitute;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class ModelCatalogTests
{
    private readonly IModelBenchmarks _benchmarks = Substitute.For<IModelBenchmarks>();
    private readonly ModelCatalog _catalog;

    public ModelCatalogTests()
    {
        _catalog = new ModelCatalog(_benchmarks);
    }

    [Fact]
    public void Lists_Models()
    {
        var ids = _catalog.Models.Select(m => m.Id);

        Assert.Equal(
            [
                "tiny", "base", "small", "medium-q5", "turbo-q5", "turbo", "cohere", "parakeet-en", "parakeet-v3",
                "parakeet-ultra", "cohere-2-nano", "canary-flash", "parakeet-110m", "qwen3-asr",
            ],
            ids);
    }

    [Fact]
    public void Ids_Are_Unique()
    {
        var ids = _catalog.Models.Select(m => m.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Credits_Every_Model()
    {
        Assert.All(_catalog.Models, m => Assert.NotNull(m.Origin));
    }

    [Fact]
    public void Scores_In_Range()
    {
        Assert.All(_catalog.Models, m =>
        {
            Assert.InRange(m.SpeedScore, 0, 100);
            Assert.InRange(m.AccuracyScore, 0, 100);
        });
    }

    [Fact]
    public void Uses_Benchmark_Scores()
    {
        var tiny = _catalog.Models[0];
        _benchmarks.Find("tiny").Returns(new ModelBenchmark(tiny.Sha256, 0, 1000, new DateOnly(2026, 12, 10)));

        var scored = _catalog.Models[0];

        Assert.Equal(100, scored.AccuracyScore);
        Assert.Equal(100, scored.SpeedScore);
    }

    [Fact]
    public void Uses_Benchmark_Gpu()
    {
        var tiny = _catalog.Models[0];
        _benchmarks.Find("tiny").Returns(new ModelBenchmark(tiny.Sha256, 0, 1000, new DateOnly(2026, 12, 10), true));

        Assert.True(_catalog.Models[0].RunsOnGpu);
    }

    [Fact]
    public void Ignores_Other_File()
    {
        _benchmarks.Find("tiny").Returns(new ModelBenchmark("other", 0, 1000, new DateOnly(2026, 12, 10)));

        Assert.Equal(0, _catalog.Models[0].AccuracyScore);
    }

    // Fails until the GumikoTranscribe.Benchmark tool has measured every model into benchmarks.json.
    [Fact]
    public void Every_Model_Is_Benchmarked()
    {
        var benchmarks = ModelBenchmarks.FromEmbeddedFile();

        Assert.All(_catalog.Models, m => Assert.Equal(m.Sha256, benchmarks.Find(m.Id)?.Sha256));
    }

    [Fact]
    public void Urls_Point_To_Files()
    {
        Assert.All(_catalog.Models, m => Assert.EndsWith("/" + m.FileName, m.Url.ToString()));
    }

    [Fact]
    public void Urls_Pin_Revision()
    {
        Assert.All(_catalog.Models, m => Assert.DoesNotContain("/resolve/main/", m.Url.ToString()));
    }

    [Fact]
    public void Lists_Languages()
    {
        var cohere = _catalog.Models.Single(m => m.Id == "cohere");

        Assert.Equal(14, cohere.Languages.Count);
        Assert.False(cohere.DetectsLanguage);
        Assert.All(_catalog.Models, m => Assert.Contains("en", m.Languages));
    }
}
