using GumikoTranscribe.Benchmark;

namespace GumikoTranscribe.Tests.Benchmark;

public class WordErrorRateTests
{
    [Fact]
    public void Perfect_Match_Is_Zero()
    {
        Assert.Equal(0, WordErrorRate.Percent("the cat sat", "the cat sat"));
    }

    [Fact]
    public void Counts_Substitution()
    {
        Assert.Equal(25, WordErrorRate.Percent("the cat sat down", "the dog sat down"));
    }

    [Fact]
    public void Counts_Insertion()
    {
        Assert.Equal(25, WordErrorRate.Percent("the cat sat down", "the big cat sat down"));
    }

    [Fact]
    public void Counts_Deletion()
    {
        Assert.Equal(25, WordErrorRate.Percent("the cat sat down", "the cat down"));
    }

    [Fact]
    public void Ignores_Case_And_Punctuation()
    {
        Assert.Equal(0, WordErrorRate.Percent("don't stop, one-hundred", "Dont stop. One hundred!"));
    }

    [Fact]
    public void Weighs_By_Words()
    {
        var percent = WordErrorRate.Percent([("a b c", "a b c"), ("d", "x")]);

        Assert.Equal(25, percent);
    }
}
