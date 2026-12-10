using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace ParrotStt.Data;

public sealed class ModelDownloader(HttpClient http, IModelStore store) : IModelDownloader
{
    private const int BufferSize = 81920;

    public async Task DownloadAsync(ModelInfo model, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        var path = store.GetPartialPath(model);
        var existing = store.GetPartialSize(model);

        // A partial file that is already complete (or too big) goes straight to the checksum,
        // which deletes it if it is wrong.
        if (existing < model.SizeBytes)
        {
            await FetchAsync(model, path, existing, progress, cancellationToken);
        }

        await VerifyAsync(model, path, cancellationToken);
    }

    private async Task FetchAsync(ModelInfo model, string path, long existing, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, model.Url);
        if (existing > 0)
        {
            request.Headers.Range = new RangeHeaderValue(existing, null);
        }

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        // 416 means the server has nothing past our offset, so the partial file is as complete as it gets.
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            return;
        }

        response.EnsureSuccessStatusCode();

        var resume = existing > 0 && response.StatusCode == HttpStatusCode.PartialContent;
        var downloaded = resume ? existing : 0;

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var file = new FileStream(
            path,
            resume ? FileMode.Append : FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            useAsync: true);

        var buffer = new byte[BufferSize];
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            downloaded += read;
            progress?.Report(new DownloadProgress(downloaded, model.SizeBytes));
        }
    }

    private async Task VerifyAsync(ModelInfo model, string path, CancellationToken cancellationToken)
    {
        byte[] hash;
        await using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true))
        {
            hash = await SHA256.HashDataAsync(file, cancellationToken);
        }

        if (!string.Equals(Convert.ToHexString(hash), model.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            store.DeletePartial(model);
            throw new ModelChecksumException($"The downloaded {model.Name} model is corrupt. Please download it again.");
        }

        store.Promote(model);
    }
}
