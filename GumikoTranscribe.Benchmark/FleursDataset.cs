using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Net.Http;

namespace GumikoTranscribe.Benchmark;

/// <param name="Id">The WAV file name without its extension.</param>
/// <param name="Transcript">The raw transcription, with case and punctuation.</param>
public sealed record FleursClip(string Id, string AudioPath, string Transcript, double Seconds);

/// <summary>
/// Google's FLEURS English test set (CC-BY 4.0), downloaded once and cached. The audio is
/// 16 kHz mono 32-bit float WAV, read with <see cref="WaveFile"/>.
/// </summary>
public sealed class FleursDataset(HttpClient http, string folder)
{
    public const string Name = "FLEURS en_us test";

    private const string BaseUrl = "https://huggingface.co/datasets/google/fleurs/resolve/main/data/en_us/";
    private const int SampleRate = 16000;

    private string TranscriptsPath => Path.Combine(folder, "test.tsv");

    private string AudioFolder => Path.Combine(folder, "audio");

    // Written after the archive is fully unpacked, so an interrupted unpack starts over.
    private string AudioDoneMarker => Path.Combine(folder, "audio.done");

    /// <summary>The first <paramref name="count"/> clips by id: a fixed sample, so runs compare.</summary>
    public async Task<IReadOnlyList<FleursClip>> LoadAsync(int count, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(folder);

        if (!File.Exists(TranscriptsPath))
        {
            await DownloadAsync("test.tsv", TranscriptsPath, cancellationToken);
        }

        if (!File.Exists(AudioDoneMarker))
        {
            await DownloadAudioAsync(cancellationToken);
        }

        var audio = Directory
            .EnumerateFiles(AudioFolder, "*.wav", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetFileNameWithoutExtension(path), StringComparer.OrdinalIgnoreCase);

        return File.ReadLines(TranscriptsPath)
            .Select(line => line.Split('\t'))
            .Where(columns => columns.Length >= 6)
            .Select(columns => new FleursClip(
                Path.GetFileNameWithoutExtension(columns[1]),
                audio.GetValueOrDefault(Path.GetFileNameWithoutExtension(columns[1])) ?? "",
                columns[2],
                long.Parse(columns[5], CultureInfo.InvariantCulture) / (double)SampleRate))
            .Where(clip => clip.AudioPath != "")
            .OrderBy(clip => clip.Id, StringComparer.Ordinal)
            .Take(count)
            .ToList();
    }

    private async Task DownloadAudioAsync(CancellationToken cancellationToken)
    {
        var archive = Path.Combine(folder, "test.tar.gz");

        await DownloadAsync("audio/test.tar.gz", archive, cancellationToken);

        Console.WriteLine("Unpacking the audio");

        if (Directory.Exists(AudioFolder))
        {
            Directory.Delete(AudioFolder, recursive: true);
        }

        Directory.CreateDirectory(AudioFolder);

        await using (var file = File.OpenRead(archive))
        await using (var gzip = new GZipStream(file, CompressionMode.Decompress))
        {
            await TarFile.ExtractToDirectoryAsync(gzip, AudioFolder, overwriteFiles: true, cancellationToken);
        }

        File.Delete(archive);
        File.WriteAllText(AudioDoneMarker, "");
    }

    // Streams to a ".partial" file first, so a cancelled download is never mistaken for a finished one.
    private async Task DownloadAsync(string relativeUrl, string path, CancellationToken cancellationToken)
    {
        Console.WriteLine($"Downloading {BaseUrl}{relativeUrl}");

        using var response = await http.GetAsync(BaseUrl + relativeUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength;
        var partial = path + ".partial";

        await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
        await using (var target = File.Create(partial))
        {
            var buffer = new byte[81920];
            long done = 0;
            int read;
            var lastPercent = -1L;

            while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                done += read;

                var percent = total > 0 ? done * 100 / total.Value : -1;

                if (percent != lastPercent && percent % 10 == 0)
                {
                    Console.WriteLine($"  {percent}%");
                    lastPercent = percent;
                }
            }
        }

        File.Move(partial, path, overwrite: true);
    }
}
