using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Tests.Controllers;

public class ClipSplitterTests
{
    private const int Frame = 512;

    private readonly ClipSplitter _splitter = new(Frame, 16000);

    [Fact]
    public void Cuts_At_Pause()
    {
        var cuts = _splitter.Add(Frames((1f, 6), (0f, 1)));

        Assert.Single(cuts);
    }

    [Fact]
    public void Keeps_Short_Clip_Whole()
    {
        var cuts = _splitter.Add(Frames((1f, 2), (0f, 1), (1f, 2)));

        Assert.Empty(cuts);
    }

    [Fact]
    public void Ignores_Short_Pause()
    {
        var cuts = _splitter.Add(Frames((1f, 6), (0f, 0.3), (1f, 1)));

        Assert.Empty(cuts);
    }

    [Fact]
    public void Cuts_Long_Speech()
    {
        var cuts = _splitter.Add(Frames((1f, 30)));

        Assert.Single(cuts);
    }

    [Fact]
    public void Silence_Has_No_Speech()
    {
        _splitter.Add(Frames((0f, 2)));

        Assert.Null(_splitter.SpeechIn(0, 2 * 16000));
    }

    [Fact]
    public void Pads_Speech_Bounds()
    {
        _splitter.Add(Frames((0f, 2), (1f, 1), (0f, 2)));

        var (start, end) = _splitter.SpeechIn(0, 5 * 16000)!.Value;

        Assert.InRange(start, 1.6 * 16000, 1.8 * 16000);
        Assert.InRange(end, 3.2 * 16000, 3.4 * 16000);
    }

    // Each pair is a probability held for some seconds.
    private static float[] Frames(params (float Probability, double Seconds)[] parts) =>
        parts.SelectMany(part => Enumerable.Repeat(part.Probability, (int)(part.Seconds * 16000 / Frame))).ToArray();
}
