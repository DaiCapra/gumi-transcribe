using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

public class TextReplacerTests
{
    [Fact]
    public void Replaces_Phrase()
    {
        Assert.Equal("Push it to GitHub.", Apply("Push it to get hub.", "get hub", "GitHub"));
    }

    [Fact]
    public void Ignores_Case()
    {
        Assert.Equal("GitHub is down", Apply("Get Hub is down", "get hub", "GitHub"));
    }

    [Fact]
    public void Matches_Whole_Words()
    {
        Assert.Equal("together hubs", Apply("together hubs", "get hub", "GitHub"));
    }

    [Fact]
    public void Allows_Extra_Spaces()
    {
        Assert.Equal("GitHub", Apply("get  hub", "get hub", "GitHub"));
    }

    [Fact]
    public void Keeps_Dollar_Signs()
    {
        Assert.Equal("costs $5", Apply("costs five dollars", "five dollars", "$5"));
    }

    [Fact]
    public void Skips_Blank_Phrase()
    {
        Assert.Equal("hello", Apply("hello", " ", "x"));
    }

    private static string Apply(string text, string heard, string written) =>
        TextReplacer.Apply(text, [new Replacement(heard, written)]);
}
