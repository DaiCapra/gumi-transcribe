using NSubstitute;
using ParrotStt.Data;

namespace ParrotStt.Tests.Data;

public class ModelCatalogTests
{
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();
    private readonly IModelBenchmarks _benchmarks = Substitute.For<IModelBenchmarks>();
    private readonly ModelCatalog _catalog;

    public ModelCatalogTests()
    {
        _settings.Load().Returns(new AppSettings());
        _catalog = new ModelCatalog(_settings, _benchmarks);
    }

    [Fact]
    public void Lists_Models()
    {
        var ids = _catalog.Models.Select(m => m.Id);

        Assert.Equal(["tiny", "base", "small", "medium-q5", "turbo-q5", "turbo"], ids);
    }

    [Fact]
    public void Ids_Are_Unique()
    {
        var ids = _catalog.Models.Select(m => m.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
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
    public void Ignores_Other_File()
    {
        _benchmarks.Find("tiny").Returns(new ModelBenchmark("other", 0, 1000, new DateOnly(2026, 12, 10)));

        Assert.Equal(0, _catalog.Models[0].AccuracyScore);
    }

    // Fails until the ParrotStt.Benchmark tool has measured every model into benchmarks.json.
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
    public void Uses_Saved_Repository()
    {
        _settings.Load().Returns(new AppSettings { ModelRepository = "me/mirror" });

        Assert.All(_catalog.Models, m => Assert.Contains("/me/mirror/", m.Url.ToString()));
    }

    [Fact]
    public void Ignores_Bad_Repository()
    {
        _settings.Load().Returns(new AppSettings { ModelRepository = "not a repo" });

        Assert.All(_catalog.Models, m => Assert.Contains(ModelRepository.Default, m.Url.ToString()));
    }
}
