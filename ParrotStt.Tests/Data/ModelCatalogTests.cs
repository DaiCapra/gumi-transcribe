using NSubstitute;
using ParrotStt.Data;

namespace ParrotStt.Tests.Data;

public class ModelCatalogTests
{
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();
    private readonly ModelCatalog _catalog;

    public ModelCatalogTests()
    {
        _settings.Load().Returns(new AppSettings());
        _catalog = new ModelCatalog(_settings);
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
