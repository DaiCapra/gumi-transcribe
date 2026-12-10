namespace GumikoTranscribe.Controllers;

/// <summary>
/// Reads the speech detector's frame probabilities for a clip being recorded, decides where to cut it into
/// pieces that can be transcribed while the rest is still recorded, and where the speech in a piece starts and
/// ends. Positions are in samples from the start of the clip.
/// </summary>
internal sealed class ClipSplitter
{
    /// <summary>A frame at or above this starts speech.</summary>
    public const float SpeechThreshold = 0.5f;

    /// <summary>Inside speech, a frame under this is silence. Lower than the start, so speech isn't cut by a dip.</summary>
    public const float SilenceThreshold = 0.35f;

    /// <summary>A pause this long ends a piece: long enough to fall between sentences, not between words.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(0.7);

    /// <summary>A piece is at least this long, so short clips stay whole and models keep their context.</summary>
    public static readonly TimeSpan MinPiece = TimeSpan.FromSeconds(5);

    /// <summary>A piece is cut here even without a pause, inside Whisper's 30 s window.</summary>
    public static readonly TimeSpan MaxPiece = TimeSpan.FromSeconds(25);

    /// <summary>Audio kept around the speech in a piece, so soft first and last sounds aren't clipped.</summary>
    public static readonly TimeSpan Padding = TimeSpan.FromSeconds(0.3);

    private readonly int _frameSamples;
    private readonly bool _cut;
    private readonly int _pauseFrames;
    private readonly int _minFrames;
    private readonly int _maxFrames;
    private readonly int _paddingSamples;
    private readonly List<bool> _speech = [];
    private bool _inSpeech;
    private int _pieceStart;
    private int _silentRun;
    private int _lastSilentFrame = -1;

    /// <param name="cut">False keeps the clip as one piece, for finding its speech only.</param>
    public ClipSplitter(int frameSamples, int sampleRate, bool cut = true)
    {
        _frameSamples = frameSamples;
        _cut = cut;
        _pauseFrames = Frames(Pause, sampleRate);
        _minFrames = Frames(MinPiece, sampleRate);
        _maxFrames = Frames(MaxPiece, sampleRate);
        _paddingSamples = (int)(Padding.TotalSeconds * sampleRate);
    }

    /// <summary>Where the current piece starts.</summary>
    public int PieceStart => _pieceStart * _frameSamples;

    /// <summary>Adds the next frames' probabilities and returns the cuts they make, in order.</summary>
    public List<int> Add(ReadOnlySpan<float> probabilities)
    {
        var cuts = new List<int>();

        foreach (var probability in probabilities)
        {
            _inSpeech = _inSpeech ? probability >= SilenceThreshold : probability >= SpeechThreshold;
            _speech.Add(_inSpeech);

            var frame = _speech.Count - 1;
            _silentRun = _inSpeech ? 0 : _silentRun + 1;

            if (!_inSpeech)
            {
                _lastSilentFrame = frame;
            }

            if (!_cut)
            {
                continue;
            }

            var length = frame + 1 - _pieceStart;

            if (_silentRun == _pauseFrames && length >= _minFrames && HasSpeech(_pieceStart, frame + 1))
            {
                // In the middle of the pause, so both pieces keep some quiet around their words.
                Cut(frame + 1 - _pauseFrames / 2, cuts);
            }
            else if (length >= _maxFrames)
            {
                // At the last quiet moment if there was a recent one, otherwise wherever we are.
                Cut(_lastSilentFrame >= _pieceStart + _minFrames ? _lastSilentFrame : frame + 1, cuts);
            }
        }

        return cuts;
    }

    /// <summary>
    /// The part of [<paramref name="start"/>, <paramref name="end"/>) from just before its first speech to just
    /// after its last, or null when it has none.
    /// </summary>
    public (int Start, int End)? SpeechIn(int start, int end)
    {
        var firstFrame = start / _frameSamples;
        var lastFrame = (end + _frameSamples - 1) / _frameSamples;
        int? first = null;
        int? last = null;

        for (var frame = firstFrame; frame < lastFrame; frame++)
        {
            if (frame < _speech.Count && _speech[frame])
            {
                first ??= frame;
                last = frame;
            }
        }

        if (first is null)
        {
            return null;
        }

        return (
            Math.Max(start, first.Value * _frameSamples - _paddingSamples),
            Math.Min(end, (last!.Value + 1) * _frameSamples + _paddingSamples));
    }

    private void Cut(int frame, List<int> cuts)
    {
        cuts.Add(frame * _frameSamples);
        _pieceStart = frame;
    }

    private bool HasSpeech(int startFrame, int endFrame)
    {
        for (var frame = startFrame; frame < endFrame; frame++)
        {
            if (_speech[frame])
            {
                return true;
            }
        }

        return false;
    }

    private int Frames(TimeSpan duration, int sampleRate) =>
        Math.Max(1, (int)Math.Round(duration.TotalSeconds * sampleRate / _frameSamples));
}
