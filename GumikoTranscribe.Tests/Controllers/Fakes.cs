using NSubstitute;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

/// <summary>A settings store substitute whose Load and Update work on <see cref="Saved"/>.</summary>
internal sealed class FakeSettings
{
    public FakeSettings(AppSettings? saved = null)
    {
        Saved = saved ?? new AppSettings();
        Store.Load().Returns(_ => Saved);
        Store.Update(Arg.Any<Func<AppSettings, AppSettings>>())
            .Returns(call => Saved = call.Arg<Func<AppSettings, AppSettings>>()(Saved));
    }

    public ISettingsStore Store { get; } = Substitute.For<ISettingsStore>();

    public AppSettings Saved { get; set; }

    /// <summary>Raises the store's Changed event with the saved settings.</summary>
    public void RaiseChanged() => Store.Changed += Raise.Event<Action<AppSettings>>(Saved);
}

internal static class TestModels
{
    public static ModelInfo Create(string id) =>
        new(id, id, $"{id} model", $"ggml-{id}.bin", new Uri($"https://example.com/{id}"), 100, "hash");

    public static IModelCatalog Catalog(params ModelInfo[] models)
    {
        var catalog = Substitute.For<IModelCatalog>();
        catalog.Models.Returns(models);

        return catalog;
    }
}
