using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class SpeechMarkersTests
{
    [Theory]
    [InlineData("[BLANK_AUDIO]")]
    [InlineData(" (music) ")]
    public void Drops_Marker(string segment)
    {
        Assert.True(SpeechMarkers.IsMarker(segment));
    }

    [Theory]
    [InlineData(" Hello there.")]
    [InlineData("(a) first and (b) second")]
    [InlineData("[")]
    public void Keeps_Speech(string segment)
    {
        Assert.False(SpeechMarkers.IsMarker(segment));
    }
}
