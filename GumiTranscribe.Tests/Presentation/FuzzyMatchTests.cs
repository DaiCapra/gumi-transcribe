using GumiTranscribe.Presentation;

namespace GumiTranscribe.Tests.Presentation;

public class FuzzyMatchTests
{
    [Theory]
    [InlineData("turbo")]
    [InlineData("lgtrb")]
    [InlineData("LARGE")]
    [InlineData("turbo large")]
    [InlineData("")]
    public void Matches(string query)
    {
        Assert.True(FuzzyMatch.Matches(query, "Large v3 Turbo"));
    }

    [Theory]
    [InlineData("tiny")]
    [InlineData("obrut")]
    [InlineData("large tiny")]
    public void Rejects(string query)
    {
        Assert.False(FuzzyMatch.Matches(query, "Large v3 Turbo"));
    }
}
