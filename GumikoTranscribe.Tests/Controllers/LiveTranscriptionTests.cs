using GumikoTranscribe.Controllers;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Controllers;

public class LiveTranscriptionTests
{
    private const int Second = 16000;

    private readonly List<int> _pieces = [];

    [Fact]
    public async Task Transcribes_Whole_Clip_Without_Detector()
    {
        var live = Create(speech: null);

        var text = await live.FinishAsync(Loud(2 * Second));

        Assert.Equal("piece 1", text);
        Assert.Equal(2 * Second, _pieces.Single());
    }

    [Fact]
    public async Task Joins_Pieces()
    {
        var live = Create(new FakeSpeech());

        var text = await live.FinishAsync([.. Loud(6 * Second), .. Quiet(Second), .. Loud(2 * Second)]);

        Assert.Equal("piece 1 piece 2", text);
    }

    [Fact]
    public async Task Skips_Silent_Clip()
    {
        var live = Create(new FakeSpeech());

        var text = await live.FinishAsync(Quiet(3 * Second));

        Assert.Equal("", text);
        Assert.Empty(_pieces);
    }

    [Fact]
    public async Task Trims_To_Speech()
    {
        var live = Create(new FakeSpeech());

        await live.FinishAsync([.. Quiet(2 * Second), .. Loud(Second), .. Quiet(2 * Second)]);

        Assert.InRange(_pieces.Single(), Second, 2 * Second);
    }

    [Fact]
    public async Task Transcribes_While_Recording()
    {
        var live = Create(new FakeSpeech());

        live.Add(Loud(6 * Second));
        live.Add(Quiet(Second));
        await WaitForAsync(() => _pieces.Count == 1);

        Assert.Equal(1, live.EarlyPieces);
    }

    [Fact]
    public async Task Reports_Text_So_Far()
    {
        var live = Create(new FakeSpeech());
        var texts = new List<PartialText>();
        live.TextChanged += texts.Add;

        await live.FinishAsync([.. Loud(6 * Second), .. Quiet(Second), .. Loud(2 * Second)]);

        Assert.Equal([new("piece 1", ""), new("piece 1 piece 2", "")], texts);
    }

    [Fact]
    public async Task Previews_While_Recording()
    {
        var live = Create(new FakeSpeech(), preview: (_, _) => Task.FromResult("so far"));
        var texts = new List<PartialText>();
        live.TextChanged += texts.Add;

        live.Add(Loud(2 * Second));
        await WaitForAsync(() => live.Previews == 1);

        Assert.Equal(new PartialText("", "so far"), Assert.Single(texts));
        Assert.Empty(_pieces);
    }

    [Fact]
    public async Task Reuses_Preview_For_Last_Piece()
    {
        var live = Create(new FakeSpeech(), preview: (_, _) => Task.FromResult("previewed"));
        var clip = Loud(2 * Second);

        live.Add(clip);
        await WaitForAsync(() => live.Previews == 1);
        var text = await live.FinishAsync(clip);

        Assert.Equal("previewed", text);
        Assert.Empty(_pieces);
        Assert.Equal(1, live.ReusedPreviews);
    }

    [Fact]
    public async Task Drops_Preview_Of_Finished_Piece()
    {
        var late = new TaskCompletionSource<string>();
        var live = Create(new FakeSpeech(), preview: (_, _) => late.Task);
        var texts = new List<PartialText>();
        live.TextChanged += texts.Add;

        live.Add(Loud(6 * Second));
        live.Add(Quiet(Second));
        await WaitForAsync(() => _pieces.Count == 1);
        late.SetResult("stale");
        await WaitForAsync(() => live.Previews == 1);

        Assert.Equal(new PartialText("piece 1", ""), Assert.Single(texts));
    }

    [Fact]
    public async Task Keeps_Splitting_During_Preview()
    {
        var stuck = new TaskCompletionSource<string>();
        var live = Create(new FakeSpeech(), preview: (_, _) => stuck.Task);

        live.Add(Loud(6 * Second));
        live.Add(Quiet(Second));
        await WaitForAsync(() => _pieces.Count == 1);

        Assert.Single(_pieces);
    }

    [Fact]
    public async Task Previews_Single_Word()
    {
        var live = Create(new FakeSpeech(), preview: (_, _) => Task.FromResult("hello"));

        live.Add(Loud(Second / 3));
        live.Add(Quiet(Second));
        await WaitForAsync(() => live.Previews == 1);

        Assert.Equal(1, live.Previews);
    }

    [Fact]
    public async Task Skips_Preview_Without_New_Speech()
    {
        var live = Create(new FakeSpeech(), preview: (_, _) => Task.FromResult("so far"));

        live.Add(Loud(2 * Second));
        await WaitForAsync(() => live.Previews == 1);
        live.Add(Quiet(2 * Second));
        await live.FinishAsync([.. Loud(2 * Second), .. Quiet(2 * Second)]);

        Assert.Equal(1, live.Previews);
    }

    [Fact]
    public async Task Uses_Clip_After_Added_Audio()
    {
        var live = Create(new FakeSpeech());
        var clip = Loud(2 * Second);

        live.Add(clip[..Second]);
        await live.FinishAsync(clip);

        Assert.Equal(2 * Second, _pieces.Single());
    }

    [Fact]
    public async Task Keeps_One_Piece_Without_Split()
    {
        var live = Create(new FakeSpeech(), split: false);

        await live.FinishAsync([.. Loud(6 * Second), .. Quiet(Second), .. Loud(2 * Second)]);

        Assert.Single(_pieces);
    }

    [Fact]
    public async Task Keeps_Silence_Without_Trim()
    {
        var live = Create(new FakeSpeech(), trim: false);

        await live.FinishAsync([.. Quiet(2 * Second), .. Loud(Second), .. Quiet(2 * Second)]);

        Assert.Equal(5 * Second, _pieces.Single());
    }

    private LiveTranscription Create(
        ISpeechStream? speech, bool split = true, bool trim = true, Func<float[], CancellationToken, Task<string>>? preview = null) =>
        new(speech, piece =>
        {
            lock (_pieces)
            {
                _pieces.Add(piece.Length);
                return Task.FromResult($"piece {_pieces.Count}");
            }
        }, split, trim, CancellationToken.None, preview);

    private static float[] Loud(int samples) => Enumerable.Repeat(0.5f, samples).ToArray();

    private static float[] Quiet(int samples) => new float[samples];

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10);
        }
    }

    /// <summary>Calls a frame speech when its first sample isn't zero.</summary>
    private sealed class FakeSpeech : ISpeechStream
    {
        private readonly List<float> _pending = [];

        public int FrameSamples => 512;

        public float[] Feed(ReadOnlySpan<float> samples)
        {
            _pending.AddRange(samples.ToArray());
            var frames = _pending.Count / FrameSamples;
            var probabilities = Enumerable.Range(0, frames).Select(i => _pending[i * FrameSamples] != 0 ? 1f : 0f).ToArray();
            _pending.RemoveRange(0, frames * FrameSamples);

            return probabilities;
        }

        public float[] Flush()
        {
            var probabilities = _pending.Count > 0 ? new[] { _pending[0] != 0 ? 1f : 0f } : [];
            _pending.Clear();

            return probabilities;
        }

        public void Dispose()
        {
        }
    }
}
