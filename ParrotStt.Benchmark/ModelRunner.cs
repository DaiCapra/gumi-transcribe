using System.Diagnostics;
using System.Text;
using Whisper.net;

namespace ParrotStt.Benchmark;

/// <param name="ProcessingSeconds">Time spent transcribing, without loading the model or the warm-up clip.</param>
public sealed record RunResult(IReadOnlyList<string> Transcripts, double AudioSeconds, double ProcessingSeconds)
{
    /// <summary>Seconds of audio transcribed per second of processing.</summary>
    public double RealTimeFactor => ProcessingSeconds > 0 ? AudioSeconds / ProcessingSeconds : 0;
}

/// <summary>Transcribes clips with one model on the CPU and times it.</summary>
public static class ModelRunner
{
    public static async Task<RunResult> RunAsync(
        string modelPath,
        IReadOnlyList<FleursClip> clips,
        int threads,
        Action<int, string> onClip,
        CancellationToken cancellationToken)
    {
        using var factory = WhisperFactory.FromPath(modelPath);
        await using var processor = factory.CreateBuilder()
            .WithLanguage("en")
            .WithThreads(threads)
            .Build();

        // Read up front, so only transcription is timed.
        var audio = clips.Select(clip => WaveFile.ReadSamples(clip.AudioPath)).ToList();

        // The first clip is slower while buffers are allocated and caches warm up.
        await TranscribeAsync(processor, audio[0], cancellationToken);

        var transcripts = new List<string>(clips.Count);
        var processing = TimeSpan.Zero;

        foreach (var samples in audio)
        {
            var started = Stopwatch.GetTimestamp();
            var text = await TranscribeAsync(processor, samples, cancellationToken);
            processing += Stopwatch.GetElapsedTime(started);

            transcripts.Add(text);
            onClip(transcripts.Count, text);
        }

        return new RunResult(transcripts, clips.Sum(clip => clip.Seconds), processing.TotalSeconds);
    }

    private static async Task<string> TranscribeAsync(WhisperProcessor processor, float[] samples, CancellationToken cancellationToken)
    {
        var text = new StringBuilder();

        await foreach (var segment in processor.ProcessAsync(samples, cancellationToken))
        {
            text.Append(segment.Text);
        }

        return text.ToString().Trim();
    }
}
