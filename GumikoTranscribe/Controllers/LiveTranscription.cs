using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Channels;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

/// <summary>
/// Transcribes one clip, starting while it is still recorded. Audio is fed to the speech detector as it
/// arrives. When splitting, at each pause between sentences the finished piece is transcribed in the
/// background, so when the hotkey is released only the last piece is left. When trimming, each piece is cut
/// to its speech, and a piece without any is skipped.
/// Without a speech detector the whole clip is transcribed on release, and trimming goes by loudness instead.
/// With a preview, the speech in the unfinished piece is also transcribed while recording, to show the text so
/// far. A preview runs beside the loop, one at a time, so audio keeps flowing to the speech detector while it
/// does. A piece whose speech is exactly what the last preview heard takes the preview's text instead of being
/// transcribed again, which often leaves nothing to do when the hotkey is released after a pause.
/// </summary>
internal sealed class LiveTranscription
{
    /// <summary>Least recorded audio between previews, in samples. A preview needs new speech too, so silence brings none.</summary>
    private const int PreviewStep = AudioSamples.WhisperSampleRate;

    /// <summary>
    /// Previews wait at least this many times as long as the last one took, so a slow model isn't kept busy
    /// previewing and still has time for the pieces.
    /// </summary>
    private const int PreviewBackoff = 2;

    private readonly ISpeechStream? _speech;
    private readonly bool _split;
    private readonly bool _trim;
    private readonly Func<float[], Task<string>> _transcribe;
    private readonly Func<float[], CancellationToken, Task<string>>? _preview;
    private readonly CancellationToken _cancellation;

    // Cancelled when no preview can help any more, so one still waiting for the model doesn't hold it up.
    private readonly CancellationTokenSource _previewStop;

    // Guards the text and counts, which previews touch from their own thread.
    private readonly object _textLock = new();
    private readonly Channel<float[]> _incoming = Channel.CreateUnbounded<float[]>(new() { SingleReader = true });
    private readonly TaskCompletionSource<float[]> _clip = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Task<string> _result;

    // Only touched by the loop, apart from those guarded by _textLock.
    private readonly List<float> _samples = [];
    private readonly StringBuilder _text = new();
    private ClipSplitter? _splitter;
    private int _previews;
    private int _reused;

    // Where the last transcribed piece ended. A preview of audio before this is already in the text. Under _textLock.
    private int _committedTo;

    // The latest preview, running or done, and the audio it heard. Its text is null when it failed.
    private Task<string?>? _previewing;
    private (int Start, int End) _previewRange = (-1, -1);

    // Where the unfinished piece's speech ended when it was last previewed.
    private int _previewedTo;

    // How much of the clip was recorded at the last preview.
    private int _previewedAt;

    // Recorded audio to wait for before the next preview, in samples. Set by previews as they finish.
    private int _previewGap = PreviewStep;

    /// <param name="speech">The clip's speech stream, owned and disposed by this, or null for none.</param>
    /// <param name="transcribe">Turns a piece into text.</param>
    /// <param name="split">Cut the clip at pauses and transcribe the pieces while it is recorded.</param>
    /// <param name="trim">Leave out the quiet around speech, and skip pieces without any.</param>
    /// <param name="preview">
    /// Turns the unfinished piece into text for <see cref="TextChanged"/> while recording, or null for none. Its token
    /// is cancelled once its text can't be used any more.
    /// </param>
    public LiveTranscription(
        ISpeechStream? speech,
        Func<float[], Task<string>> transcribe,
        bool split,
        bool trim,
        CancellationToken cancellation,
        Func<float[], CancellationToken, Task<string>>? preview = null)
    {
        _speech = speech;
        _split = split;
        _trim = trim;
        _transcribe = transcribe;
        _preview = preview;
        _cancellation = cancellation;
        _previewStop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        _result = Task.Run(RunAsync, CancellationToken.None);

        // A cancelled clip is never finished; its failure must not go unobserved.
        _result.ContinueWith(task => task.Exception, TaskContinuationOptions.OnlyOnFaulted);
    }

    /// <summary>
    /// The clip's text so far, raised after each piece that adds to it and after each preview while recording,
    /// which adds the unfinished piece's text. Raised on a background thread, one call at a time.
    /// </summary>
    public event Action<PartialText>? TextChanged;

    /// <summary>Pieces transcribed before the hotkey was released.</summary>
    public int EarlyPieces { get; private set; }

    /// <summary>Previews of the unfinished piece that finished.</summary>
    public int Previews
    {
        get
        {
            lock (_textLock)
            {
                return _previews;
            }
        }
    }

    /// <summary>Pieces that took a preview's text instead of being transcribed again.</summary>
    public int ReusedPreviews
    {
        get
        {
            lock (_textLock)
            {
                return _reused;
            }
        }
    }

    /// <summary>Adds recorded audio, 16 kHz mono. Safe from any thread; audio after <see cref="FinishAsync"/> is ignored.</summary>
    public void Add(float[] samples) => _incoming.Writer.TryWrite(samples);

    /// <summary>
    /// Ends the clip and returns its text. <paramref name="clip"/> is the whole recording; any of it not
    /// already added is handled here, so it works even when nothing was added while recording.
    /// </summary>
    public Task<string> FinishAsync(float[] clip)
    {
        _clip.TrySetResult(clip);
        _incoming.Writer.TryComplete();

        return _result;
    }

    private async Task<string> RunAsync()
    {
        try
        {
            if (_speech is not null)
            {
                _splitter = new ClipSplitter(_speech.FrameSamples, AudioSamples.WhisperSampleRate, cut: _split);

                await foreach (var samples in _incoming.Reader.ReadAllAsync(_cancellation))
                {
                    await AddAsync(samples);
                    StartPreview();
                }
            }
            else
            {
                await _incoming.Reader.Completion.WaitAsync(_cancellation);
            }

            var clip = await _clip.Task.WaitAsync(_cancellation);

            if (_speech is null)
            {
                Commit(await TranscribeAsync(_trim ? AudioSamples.TrimSilence(clip) : clip), clip.Length);
                return _text.ToString();
            }

            // The recorder's clip is the authority: take whatever of it the stream didn't deliver.
            if (clip.Length > _samples.Count)
            {
                await AddAsync(clip[_samples.Count..]);
            }

            var pieces = Split(_speech.Flush());
            pieces.Add((_splitter!.PieceStart, _samples.Count));

            // Only a preview of the last piece's speech can still be used; any other would just hold up the model.
            if (SpeechIn(pieces[^1].Start, pieces[^1].End) != _previewRange)
            {
                _previewStop.Cancel();
            }

            foreach (var (pieceStart, pieceEnd) in pieces)
            {
                await TranscribePieceAsync(pieceStart, pieceEnd);
            }

            return _text.ToString();
        }
        finally
        {
            _previewStop.Cancel();
            _speech?.Dispose();
        }
    }

    private async Task AddAsync(float[] samples)
    {
        _samples.AddRange(samples);

        foreach (var (pieceStart, pieceEnd) in Split(_speech!.Feed(samples)))
        {
            if (!_clip.Task.IsCompleted)
            {
                EarlyPieces++;
            }

            await TranscribePieceAsync(pieceStart, pieceEnd);
        }
    }

    /// <summary>
    /// Starts transcribing the speech in the unfinished piece once enough has been recorded since the last
    /// preview and some of it is new speech, even a single word. Only while recording, when no preview is
    /// running and the loop is caught up with the microphone.
    /// </summary>
    private void StartPreview()
    {
        if (_preview is null || _clip.Task.IsCompleted || _previewing is { IsCompleted: false } || _incoming.Reader.TryPeek(out _))
        {
            return;
        }

        if (_samples.Count - _previewedAt < Volatile.Read(ref _previewGap))
        {
            return;
        }

        if (_splitter!.SpeechIn(_splitter.PieceStart, _samples.Count) is not var (start, end) || end <= _previewedTo)
        {
            return;
        }

        _previewedTo = end;
        _previewedAt = _samples.Count;
        _previewRange = (start, end);
        _previewing = PreviewAsync(Slice(start, end), _splitter.PieceStart);
    }

    /// <summary>
    /// Shows the preview's text after the text so far, unless its piece was finished meanwhile or recording
    /// ended. Returns the text, or null when the preview failed.
    /// </summary>
    private async Task<string?> PreviewAsync(float[] audio, int pieceStart)
    {
        var started = Stopwatch.GetTimestamp();
        string text;

        try
        {
            text = (await _preview!(audio, _previewStop.Token)).Trim();
        }
        catch (Exception)
        {
            // Only the overlay misses this one; a real failure also fails the clip's own pieces.
            return null;
        }

        var took = Stopwatch.GetElapsedTime(started);
        Volatile.Write(ref _previewGap, Math.Max(PreviewStep, (int)(took.TotalSeconds * PreviewBackoff * AudioSamples.WhisperSampleRate)));

        lock (_textLock)
        {
            _previews++;

            if (pieceStart >= _committedTo && !_clip.Task.IsCompleted)
            {
                RaiseTextChanged(text);
            }
        }

        return text;
    }

    // The pieces the new probabilities complete.
    private List<(int Start, int End)> Split(float[] probabilities)
    {
        var start = _splitter!.PieceStart;
        var pieces = new List<(int, int)>();

        foreach (var cut in _splitter.Add(probabilities))
        {
            pieces.Add((start, Math.Min(cut, _samples.Count)));
            start = cut;
        }

        return pieces;
    }

    /// <summary>The audio of [<paramref name="start"/>, <paramref name="end"/>) to transcribe, or null when there is none.</summary>
    private (int Start, int End)? SpeechIn(int start, int end) => _trim ? _splitter!.SpeechIn(start, end) : (start, end);

    private async Task TranscribePieceAsync(int start, int end)
    {
        if (SpeechIn(start, end) is not var (speechStart, speechEnd))
        {
            Commit("", end);
            return;
        }

        if ((speechStart, speechEnd) == _previewRange && await _previewing! is { } previewed)
        {
            lock (_textLock)
            {
                _reused++;
            }

            Commit(previewed, end);
            return;
        }

        Commit(await TranscribeAsync(Slice(speechStart, speechEnd)), end);
    }

    private async Task<string> TranscribeAsync(float[] piece)
    {
        if (piece.Length == 0)
        {
            return "";
        }

        _cancellation.ThrowIfCancellationRequested();

        return (await _transcribe(piece)).Trim();
    }

    /// <summary>Adds a finished piece's text, which ended at <paramref name="end"/>, to the clip's text.</summary>
    private void Commit(string text, int end)
    {
        lock (_textLock)
        {
            _committedTo = end;

            if (text.Length > 0)
            {
                _text.Append(_text.Length > 0 ? " " : "").Append(text);
                RaiseTextChanged("");
            }
        }
    }

    /// <summary>
    /// Raises <see cref="TextChanged"/> with the finished pieces' text and <paramref name="unfinished"/>.
    /// Called under _textLock.
    /// </summary>
    private void RaiseTextChanged(string unfinished)
    {
        if (TextChanged is { } changed && (_text.Length > 0 || unfinished.Length > 0))
        {
            changed(new PartialText(_text.ToString(), unfinished));
        }
    }

    private float[] Slice(int start, int end) => CollectionsMarshal.AsSpan(_samples)[start..end].ToArray();
}
