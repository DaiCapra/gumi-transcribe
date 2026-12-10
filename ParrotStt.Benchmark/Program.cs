using System.Net.Http;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using ParrotStt.Benchmark;
using ParrotStt.Data;

// Measures each catalog model's word error rate and speed on FLEURS English and merges the
// results into ParrotStt/Data/benchmarks.json. Run from the repo:
//   dotnet run -c Release --project ParrotStt.Benchmark -- [--models tiny,base] [--clips 100] [--threads 8] [--output <path>]

var options = Options.Parse(args);

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

var paths = AppPaths.Default;
using var http = new HttpClient();
var settings = new SettingsStore(paths);
var store = new ModelStore(paths);
var downloader = new ModelDownloader(http, store);
var catalog = new ModelCatalog(settings, new ModelBenchmarks(new BenchmarkResults()));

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

    Console.WriteLine($"{clips.Count} clips, {datasetInfo.AudioSeconds:0} s of audio, {options.Threads} threads, writing to {options.Output}");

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
            (done, _) => Console.Write($"\r  {done}/{clips.Count}"),
            cancellation.Token);

        Console.WriteLine();

        var wordErrorRate = WordErrorRate.Percent(clips.Zip(run.Transcripts, (clip, text) => (clip.Transcript, text)));
        var result = new ModelBenchmark(
            model.Sha256,
            Math.Round(wordErrorRate, 2),
            Math.Round(run.RealTimeFactor, 2),
            DateOnly.FromDateTime(DateTime.Now));

        Console.WriteLine(
            $"  {result.WordErrorRate:0.00}% word errors (accuracy {ModelScores.Accuracy(result.WordErrorRate)}), " +
            $"{result.RealTimeFactor:0.00}x real time (speed {ModelScores.Speed(result.RealTimeFactor)})");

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

internal sealed record Options(IReadOnlySet<string>? Models, int Clips, int Threads, string Output)
{
    public static Options Parse(string[] args)
    {
        // whisper.cpp tends to run best near the physical core count; half the logical
        // processors is that on most CPUs with two threads per core.
        var options = new Options(null, 100, Math.Max(1, Environment.ProcessorCount / 2), DefaultOutput());

        for (var i = 0; i + 1 < args.Length; i += 2)
        {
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

    // The repo's ParrotStt/Data/benchmarks.json, found by walking up to the solution file.
    private static string DefaultOutput()
    {
        for (var folder = new DirectoryInfo(Directory.GetCurrentDirectory()); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "ParrotStt.sln")))
            {
                return Path.Combine(folder.FullName, "ParrotStt", "Data", "benchmarks.json");
            }
        }

        return Path.GetFullPath("benchmarks.json");
    }
}
