using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using Whisper.net;
using Whisper.net.LibraryLoader;
using Whisper.net.Logger;

namespace GumiTranscribe.Data;

/// <summary>Runs Whisper models with Whisper.net (whisper.cpp). All Whisper.net code stays in this class.</summary>
public sealed partial class Transcriber : ITranscriber, IDisposable
{
    // whisper.cpp lists the Vulkan devices only the first time it starts, so names are kept for the whole process.
    private static readonly ConcurrentDictionary<int, string> _vulkanDevices = new();
    private static readonly IDisposable _whisperLog;
    private static string? _lastBackend;

    private readonly IAppLog? _log;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private WhisperFactory? _factory;
    private WhisperProcessor? _processor;
    private Accelerator _accelerator;

    static Transcriber()
    {
        // One native runtime per process. The Vulkan build also runs on the CPU, so it serves both
        // accelerators; the CPU-only build is the fallback when Vulkan can't load at all, such as with no driver.
        RuntimeOptions.RuntimeLibraryOrder = [RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu];
        _whisperLog = LogProvider.AddLogger(OnWhisperLog);
    }

    public Transcriber(IAppLog? log = null)
    {
        _log = log;
    }

    public string? LoadedModelPath { get; private set; }

    public bool UsesGpu { get; private set; }

    public string? Device { get; private set; }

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
                if (accelerator == Accelerator.Gpu)
                {
                    try
                    {
                        Open(modelPath, useGpu: true);
                        return;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _log?.Write($"The GPU could not load the model, using the CPU instead: {ex.Message}");
                    }
                }

                Open(modelPath, useGpu: false);
            }, cancellationToken);

            LoadedModelPath = modelPath;
            _accelerator = accelerator;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Reads a device from whisper.cpp's list, such as "ggml_vulkan: 0 = NVIDIA GeForce GTX 1650 (NVIDIA) | uma: 0 | ...".</summary>
    public static (int Index, string Name)? ParseVulkanDevice(string line)
    {
        var match = VulkanDeviceLine().Match(line);

        return match.Success ? (int.Parse(match.Groups[1].Value), match.Groups[2].Value.Trim()) : null;
    }

    /// <summary>
    /// Reads where a model's weights were loaded, from "whisper_model_load:      Vulkan0 total size =    77.11 MB":
    /// "Vulkan0" for a GPU, "" for the CPU. Null for any other line. This line comes while loading; the
    /// "using Vulkan0 backend" line only comes with the first clip.
    /// </summary>
    public static string? ParseBackend(string line)
    {
        var match = ModelLoadLine().Match(line);

        if (!match.Success)
        {
            return null;
        }

        var backend = match.Groups[1].Value;

        return backend.StartsWith("CPU", StringComparison.OrdinalIgnoreCase) ? "" : backend;
    }

    private void Open(string modelPath, bool useGpu)
    {
        _lastBackend = null;

        var factory = WhisperFactory.FromPath(modelPath, new WhisperFactoryOptions { UseGpu = useGpu });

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

        // whisper.cpp quietly uses the CPU when asked for a GPU it can't find, so read what it actually did.
        var backend = _lastBackend;
        UsesGpu = useGpu && !string.IsNullOrEmpty(backend);
        Device = UsesGpu ? DeviceName(backend!) : "CPU";

        if (UsesGpu)
        {
            WarmUp();
        }
    }

    /// <summary>
    /// The first clip on a GPU compiles its shaders, which took about 10 s on a GTX 1650. A second of silence
    /// pays that while the model loads instead of on the user's first clip. Not done on the CPU, where it would
    /// cost a full clip's work and gain nothing.
    /// </summary>
    private void WarmUp()
    {
        var silence = new float[AudioSamples.MinWhisperSamples];

        Task.Run(async () =>
        {
            await foreach (var _ in _processor!.ProcessAsync(silence))
            {
            }
        }).GetAwaiter().GetResult();
    }

    private static string DeviceName(string backend)
    {
        var match = VulkanBackend().Match(backend);

        return match.Success && _vulkanDevices.TryGetValue(int.Parse(match.Groups[1].Value), out var name)
            ? name
            : backend;
    }

    private static void OnWhisperLog(WhisperLogLevel level, string? message)
    {
        if (message is null)
        {
            return;
        }

        if (ParseVulkanDevice(message) is { } device)
        {
            _vulkanDevices[device.Index] = device.Name;
        }
        else if (ParseBackend(message) is { } backend)
        {
            _lastBackend = backend;
        }
    }

    [GeneratedRegex(@"ggml_vulkan: (\d+) = ([^(|]+)")]
    private static partial Regex VulkanDeviceLine();

    [GeneratedRegex(@"whisper_model_load:\s+(\S+) total size")]
    private static partial Regex ModelLoadLine();

    [GeneratedRegex(@"^Vulkan(\d+)$")]
    private static partial Regex VulkanBackend();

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

    // Whisper.net fixes the language when the model loads, so this always detects it and ignores language.
    public async Task<string> TranscribeAsync(float[] samples, string? language = null, CancellationToken cancellationToken = default)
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
        UsesGpu = false;
        Device = null;
    }
}
