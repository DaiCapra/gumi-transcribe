using NSubstitute;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

public class WordsControllerTests
{
    private readonly FakeSettings _settings = new(new AppSettings());
    private readonly ICorrectionsStore _corrections = Substitute.For<ICorrectionsStore>();
    private IReadOnlyList<Correction> _savedCorrections = [];
    private readonly WordsController _controller;

    public WordsControllerTests()
    {
        _corrections.List().Returns(_ => _savedCorrections);
        _corrections.When(store => store.Save(Arg.Any<IReadOnlyList<Correction>>()))
            .Do(call => _savedCorrections = call.Arg<IReadOnlyList<Correction>>());
        _controller = new WordsController(_settings.Store, _corrections, Substitute.For<IAppLog>());
    }

    [Fact]
    public async Task Saves_Words()
    {
        await _controller.SaveAsync([" GitHub ", "", "github", "Gumiko"], []);

        Assert.Equal(["GitHub", "Gumiko"], _settings.Saved.Vocabulary);
    }

    [Fact]
    public async Task Skips_Blank_Replacements()
    {
        await _controller.SaveAsync([], [new WordReplacement(" ", "x"), new WordReplacement(" get hub ", "GitHub ")]);

        Assert.Equal([new Replacement("get hub", "GitHub")], _settings.Saved.Replacements);
    }

    [Fact]
    public async Task Reads_Saved_Words()
    {
        await _controller.SaveAsync(["GitHub"], [new WordReplacement("get hub", "GitHub")]);

        var state = await _controller.GetAsync();

        Assert.Equal(["GitHub"], state.Vocabulary);
        Assert.Equal([new WordReplacement("get hub", "GitHub")], state.Replacements);
    }

    [Fact]
    public async Task Skips_Half_Corrections()
    {
        await _controller.SaveCorrectionsAsync([new SentenceCorrection("their going", " "), new SentenceCorrection(" a ", " b ")]);

        Assert.Equal([new Correction("a", "b")], _savedCorrections);
    }

    [Fact]
    public async Task Adds_Correction_First()
    {
        _savedCorrections = [new Correction("a", "b")];

        await _controller.AddCorrectionAsync(" their going ");

        Assert.Equal(new Correction("their going", "their going"), _savedCorrections[0]);
        Assert.Equal(2, _savedCorrections.Count);
    }

    [Fact]
    public async Task Announces_Added_Correction()
    {
        var added = false;
        _controller.CorrectionAdded += () => added = true;

        await _controller.AddCorrectionAsync("their going");

        Assert.True(added);
    }
}
