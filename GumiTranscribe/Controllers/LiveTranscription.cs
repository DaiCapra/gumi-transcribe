using System.Text;
using System.Threading.Channels;
using GumiTranscribe.Data;

namespace GumiTranscribe.Controllers;

/// <summary>
/// Transcribes one clip, starting while it is still recorded. Audio is fed to the speech detector as it
/// arrives; at each pause between sentences the finished piece is transcribed in the background, so when the
/// hotkey is released only the last piece is left. Each piece is trimmed to its speech, and a piece without
/// any is skipped.
/// Without a speech detector the whole clip is transcribed on release, trimmed by loudness instead.
/// </summary>
internal sealed class LiveTranscription
{
    private readonly ISpeechStream? _speech;
    private readonly Func<float[], Task<string>> _transcribe;
    private readonly CancellationToken _cancellation;
    private readonly Channel<float[]> _incoming = Channel.CreateUnbounded<float[]>(new() { SingleReader = true });
    private readonly TaskCompletionSource<float[]> _clip = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Task<string> _result;

    // Only touched by the loop.
    private readonly List<float> _samples = [];
    private readonly StringBuilder _text = new();
    private ClipSplitter? _splitter;

    /// <param name="speech">The clip's speech stream, owned and disposed by this, or null for none.</param>
    /// <param name="transcribe">Turns a piece into text.</param>
    public LiveTranscription(ISpeechStream? speech, Func<float[], Task<string>> transcribe, CancellationToken cancellation)
    {
        _speech = speech;
        _transcribe = transcribe;
        _cancellation = cancellation;
        _result = Task.Run(RunAsync, CancellationToken.None);

        // A cancelled clip is never finished; its failure must not go unobserved.
        _result.ContinueWith(task => task.Exception, TaskContinuationOptions.OnlyOnFaulted);
    }

    /// <summary>Pieces transcribed before the hotkey was released.</summary>
    public int EarlyPieces { get; private set; }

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
                _splitter = new ClipSplitter(_speech.FrameSamples, AudioSamples.WhisperSampleRate);

                await foreach (var samples in _incoming.Reader.ReadAllAsync(_cancellation))
                {
                    await AddAsync(samples);
                }
            }
            else
            {
                await _incoming.Reader.Completion.WaitAsync(_cancellation);
            }

            var clip = await _clip.Task.WaitAsync(_cancellation);

            if (_speech is null)
            {
                await TranscribeAsync(AudioSamples.TrimSilence(clip));
                return _text.ToString();
            }

            // The recorder's clip is the authority: take whatever of it the stream didn't deliver.
            if (clip.Length > _samples.Count)
            {
                await AddAsync(clip[_samples.Count..]);
            }

            foreach (var (pieceStart, pieceEnd) in Split(_speech.Flush()))
            {
                await TranscribePieceAsync(pieceStart, pieceEnd);
            }

            await TranscribePieceAsync(_splitter!.PieceStart, _samples.Count);

            return _text.ToString();
        }
        finally
        {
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

    private async Task TranscribePieceAsync(int start, int end)
    {
        if (_splitter!.SpeechIn(start, end) is not var (speechStart, speechEnd))
        {
            return;
        }

        await TranscribeAsync(_samples.GetRange(speechStart, speechEnd - speechStart).ToArray());
    }

    private async Task TranscribeAsync(float[] piece)
    {
        if (piece.Length == 0)
        {
            return;
        }

        _cancellation.ThrowIfCancellationRequested();
        var text = (await _transcribe(piece)).Trim();

        if (text.Length > 0)
        {
            _text.Append(_text.Length > 0 ? " " : "").Append(text);
        }
    }
}
