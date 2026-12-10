using System.Net.Http;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using GumikoTranscribe.Benchmark;
using GumikoTranscribe.Data;

// Measures each catalog model's word error rate and speed on FLEURS English and merges the
// results into GumikoTranscribe/Data/benchmarks.json. Run from the repo:
//   dotnet run -c Release --project GumikoTranscribe.Benchmark --artifacts-path artifacts/benchmark -- [--models tiny,base] [--clips 100]
//     [--threads 8] [--output <path>] [--gpu]
// The artifacts path builds into its own folder, so a running app, which locks its own bin folder, can't fail the build.
// Scores are measured on the CPU so they mean the same on every machine; a --gpu run is only printed.
// Each model is also loaded once on the GPU, to record whether it runs there, which needs a machine with one.

var options = Options.Parse(args);

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

// Before any model loads: the library starts once, and a CPU-only start could not try the GPU later.
var gpuAvailable = TranscribeCppTranscriber.GpuAvailable();

if (!gpuAvailable && !options.Gpu)
{
    Console.WriteLine("No GPU found, so whether each model runs on one is not recorded");
}

var paths = AppPaths.Default;
using var http = new HttpClient();
var store = new ModelStore(paths);
var downloader = new ModelDownloader(http, store);
var catalog = new ModelCatalog(new ModelBenchmarks(new BenchmarkResults()));

var models = catalog.Models
    .Where(model => options.Models is null || options.Models.Contains(model.Id))
    .ToList();

var unknown = options.Models?.Except(catalog.Models.Select(m => m.Id)).ToList() ?? [];
if (unknown.Count > 0)
{
    Console.Error.WriteLine($"Unknown models: {string.Join(", ", unknown)}");
    return 1;
}

try
{
    var dataset = new FleursDataset(http, Path.Combine(paths.Root, "benchmark", "fleurs-en_us"));
    var clips = await dataset.LoadAsync(options.Clips, cancellation.Token);

    if (clips.Count == 0)
    {
        Console.Error.WriteLine("No clips were found.");
        return 1;
    }

    var datasetInfo = new BenchmarkDataset(FleursDataset.Name, clips.Select(c => c.Id).ToList(), Math.Round(clips.Sum(c => c.Seconds), 1));
    var machine = new BenchmarkMachine(CpuName(), options.Threads, RuntimeInformation.OSDescription);

    Console.WriteLine(
        $"{clips.Count} clips, {datasetInfo.AudioSeconds:0} s of audio, on the {(options.Gpu ? "GPU" : $"CPU with {options.Threads} threads")}, " +
        (options.Gpu ? "not saved" : $"writing to {options.Output}"));

    foreach (var model in models)
    {
        if (!store.IsDownloaded(model))
        {
            Console.WriteLine($"Downloading {model.Name}");
            await downloader.DownloadAsync(model, null, cancellation.Token);
        }

        Console.WriteLine($"Measuring {model.Name}");

        var run = await ModelRunner.RunAsync(
            store.GetPath(model),
            clips,
            options.Threads,
            options.Gpu,
            (done, _) => Console.Write($"\r  {done}/{clips.Count}"),
            cancellation.Token);

        Console.WriteLine();

        var wordErrorRate = WordErrorRate.Percent(clips.Zip(run.Transcripts, (clip, text) => (clip.Transcript, text)));
        bool? runsOnGpu = gpuAvailable && !options.Gpu
            ? await ModelRunner.RunsOnGpuAsync(store.GetPath(model), cancellation.Token)
            : null;
        var result = new ModelBenchmark(
            model.Sha256,
            Math.Round(wordErrorRate, 2),
            Math.Round(run.RealTimeFactor, 2),
            DateOnly.FromDateTime(DateTime.Now),
            runsOnGpu);

        Console.WriteLine(
            $"  {result.WordErrorRate:0.00}% word errors (accuracy {ModelScores.Accuracy(result.WordErrorRate)}), " +
            $"{result.RealTimeFactor:0.00}x real time (speed {ModelScores.Speed(result.RealTimeFactor)})" +
            (runsOnGpu is null ? "" : runsOnGpu.Value ? ", runs on the GPU" : ", CPU only"));

        if (options.Gpu)
        {
            continue;
        }

        // Saved after each model, so a long run that is stopped keeps what it finished.
        var merged = BenchmarkFile.Merge(
            BenchmarkFile.Read(options.Output),
            datasetInfo,
            machine,
            new Dictionary<string, ModelBenchmark> { [model.Id] = result },
            out var dropped);

        if (dropped.Count > 0)
        {
            Console.WriteLine($"  Dropped results measured on other clips: {string.Join(", ", dropped)}");
        }

        BenchmarkFile.Write(options.Output, merged);
    }

    return 0;
}
catch (OperationCanceledException)
{
    Console.WriteLine();
    Console.WriteLine("Stopped.");
    return 1;
}

static string CpuName() =>
    Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) is string name
        ? name.Trim()
        : "Unknown CPU";

internal sealed record Options(IReadOnlySet<string>? Models, int Clips, int Threads, string Output, bool Gpu)
{
    public static Options Parse(string[] args)
    {
        // ggml tends to run best near the physical core count; half the logical
        // processors is that on most CPUs with two threads per core.
        var options = new Options(null, 100, Math.Max(1, Environment.ProcessorCount / 2), DefaultOutput(), false);

        for (var i = 0; i < args.Length; i += 2)
        {
            if (args[i] == "--gpu")
            {
                options = options with { Gpu = true };
                i--;
                continue;
            }

            if (i + 1 >= args.Length)
            {
                throw new ArgumentException($"{args[i]} needs a value");
            }

            options = args[i] switch
            {
                "--models" => options with { Models = args[i + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet() },
                "--clips" => options with { Clips = int.Parse(args[i + 1]) },
                "--threads" => options with { Threads = int.Parse(args[i + 1]) },
                "--output" => options with { Output = Path.GetFullPath(args[i + 1]) },
                _ => throw new ArgumentException($"Unknown option {args[i]}"),
            };
        }

        return options;
    }

    // The repo's GumikoTranscribe/Data/benchmarks.json, found by walking up to the solution file.
    private static string DefaultOutput()
    {
        for (var folder = new DirectoryInfo(Directory.GetCurrentDirectory()); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "GumikoTranscribe.sln")))
            {
                return Path.Combine(folder.FullName, "GumikoTranscribe", "Data", "benchmarks.json");
            }
        }

        return Path.GetFullPath("benchmarks.json");
    }
}
