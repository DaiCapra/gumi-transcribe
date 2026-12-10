using GumikoTranscribe.Presentation.Overlay;

namespace GumikoTranscribe.Tests.Presentation;

public class NewWordsTests
{
    [Fact]
    public void Keeps_Same_Text()
    {
        Assert.Equal(new WordMatch(0, 3), NewWords.Find(["a", "b", "c"], ["a", "b", "c"]));
    }

    [Fact]
    public void Finds_Added_Words()
    {
        Assert.Equal(new WordMatch(0, 2), NewWords.Find(["a", "b"], ["a", "b", "c", "d"]));
    }

    [Fact]
    public void Survives_Front_Cut()
    {
        Assert.Equal(new WordMatch(1, 2), NewWords.Find(["a", "b", "c"], ["b", "c", "d"]));
    }

    [Fact]
    public void Stops_At_Changed_Word()
    {
        Assert.Equal(new WordMatch(0, 1), NewWords.Find(["a", "b", "c"], ["a", "x", "c"]));
    }

    [Fact]
    public void All_New_At_Start()
    {
        Assert.Equal(new WordMatch(0, 0), NewWords.Find([], ["a"]));
    }
}
