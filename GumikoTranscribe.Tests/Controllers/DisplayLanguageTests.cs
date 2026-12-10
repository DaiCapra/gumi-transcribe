using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

/// <summary>Runs alone, since the display language is shared by the whole process.</summary>
[CollectionDefinition(nameof(DisplayLanguageTests), DisableParallelization = true)]
public sealed class DisplayLanguageCollection;

[Collection(nameof(DisplayLanguageTests))]
public sealed class DisplayLanguageTests : IDisposable
{
    private readonly FakeSettings _settings = new(new AppSettings());
    private readonly SettingsController _controller;

    public DisplayLanguageTests()
    {
        _controller = new SettingsController(
            _settings.Store,
            TestModels.Catalog(TestModels.Create("tiny")),
            new AppPaths("C:\\data"),
            Substitute.For<IFolderOpener>(),
            Substitute.For<IStartupRegistration>(),
            Substitute.For<IAudioDevices>(),
            Substitute.For<IAppLog>());
    }

    public void Dispose() => Strings.Culture = null;

    [Fact]
    public async Task Switches_Text()
    {
        await _controller.SetDisplayLanguageAsync("fr");

        Assert.Equal("Paramètres", Strings.Tab_Settings);
    }

    [Fact]
    public async Task Switches_Text_In_Async_Code()
    {
        await Task.Run(() => _controller.SetDisplayLanguageAsync("de"));

        Assert.Equal("Einstellungen", Strings.Tab_Settings);
    }

    [Fact]
    public async Task Saves_Before_Raising()
    {
        string? saved = "unset";
        _controller.DisplayLanguageChanged += (_, _) => saved = _settings.Saved.DisplayLanguage;

        await _controller.SetDisplayLanguageAsync("fr");

        Assert.Equal("fr", saved);
    }

    [Fact]
    public void Applies_Saved_Language()
    {
        _settings.Saved = _settings.Saved with { DisplayLanguage = "sv" };

        _controller.ApplyDisplayLanguage();

        Assert.Equal("Inställningar", Strings.Tab_Settings);
    }
}
