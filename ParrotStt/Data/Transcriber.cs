using System.Text;
using Whisper.net;
using Whisper.net.LibraryLoader;

namespace ParrotStt.Data;

/// <summary>Runs Whisper models with Whisper.net (whisper.cpp). All Whisper.net code stays in this class.</summary>
public sealed class Transcriber : ITranscriber, IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private WhisperFactory? _factory;
    private WhisperProcessor? _processor;
    private Accelerator _accelerator;

    public string? LoadedModelPath { get; private set; }

    public string? Runtime { get; private set; }

    public async Task LoadAsync(string modelPath, Accelerator accelerator, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);

        try
        {
            if (_processor is not null && LoadedModelPath == modelPath && _accelerator == accelerator)
            {
                return;
            }

            await UnloadCoreAsync();

            // Loading reads hundreds of megabytes and can take seconds, so keep it off the caller's thread.
            await Task.Run(() =>
            {
                var factory = WhisperFactory.FromPath(modelPath, new WhisperFactoryOptions { UseGpu = false });

                try
                {
                    _processor = factory.CreateBuilder()
                        .WithLanguage("auto")
                        .Build();
                }
                catch
                {
                    factory.Dispose();
                    throw;
                }

                _factory = factory;
            }, cancellationToken);

            LoadedModelPath = modelPath;
            Runtime = RuntimeOptions.LoadedLibrary?.ToString();
            _accelerator = accelerator;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UnloadAsync()
    {
        await _gate.WaitAsync();

        try
        {
            await UnloadCoreAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> TranscribeAsync(float[] samples, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);

        try
        {
            var processor = _processor ?? throw new InvalidOperationException("No speech model is loaded.");
            var padded = AudioSamples.PadForWhisper(samples);

            return await Task.Run(async () =>
            {
                var text = new StringBuilder();

                await foreach (var segment in processor.ProcessAsync(padded, cancellationToken))
                {
                    if (!IsNonSpeechMarker(segment.Text))
                    {
                        text.Append(segment.Text);
                    }
                }

                return text.ToString().Trim();
            }, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Whisper writes markers such as "[BLANK_AUDIO]" or "(music)" instead of words for sounds that
    /// aren't speech. A segment that is only such a marker is dropped; brackets inside speech are kept.
    /// </summary>
    public static bool IsNonSpeechMarker(string segment)
    {
        var text = segment.Trim();

        return text.Length >= 2
            && ((text[0] == '[' && text[^1] == ']') || (text[0] == '(' && text[^1] == ')'))
            && text.IndexOfAny([']', ')'], 1) == text.Length - 1;
    }

    public void Dispose()
    {
        _processor?.Dispose();
        _factory?.Dispose();
    }

    private async Task UnloadCoreAsync()
    {
        if (_processor is not null)
        {
            await _processor.DisposeAsync();
        }

        _factory?.Dispose();
        _processor = null;
        _factory = null;
        LoadedModelPath = null;
        Runtime = null;
    }
}
