using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class ModelScoresTests
{
    [Fact]
    public void Zero_Errors_Scores_100()
    {
        Assert.Equal(100, ModelScores.Accuracy(0));
    }

    [Fact]
    public void More_Errors_Score_Lower()
    {
        Assert.True(ModelScores.Accuracy(12) < ModelScores.Accuracy(5));
    }

    [Fact]
    public void Faster_Scores_Higher()
    {
        Assert.True(ModelScores.Speed(20) > ModelScores.Speed(4));
    }

    [Fact]
    public void Scores_Stay_In_Range()
    {
        Assert.Equal(0, ModelScores.Speed(0));
        Assert.Equal(0, ModelScores.Accuracy(1000));
        Assert.Equal(100, ModelScores.Speed(1000));
    }
}
