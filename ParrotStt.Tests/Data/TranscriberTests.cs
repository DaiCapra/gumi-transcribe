using ParrotStt.Data;

namespace ParrotStt.Tests.Data;

public class TranscriberTests
{
    [Theory]
    [InlineData("[BLANK_AUDIO]")]
    [InlineData(" (music) ")]
    public void Drops_Marker(string segment)
    {
        Assert.True(Transcriber.IsNonSpeechMarker(segment));
    }

    [Theory]
    [InlineData(" Hello there.")]
    [InlineData("(a) first and (b) second")]
    [InlineData("[")]
    public void Keeps_Speech(string segment)
    {
        Assert.False(Transcriber.IsNonSpeechMarker(segment));
    }

    [Fact]
    public async Task Rejects_Without_Model()
    {
        using var transcriber = new Transcriber();

        await Assert.ThrowsAsync<InvalidOperationException>(() => transcriber.TranscribeAsync(new float[16000]));
    }
}
