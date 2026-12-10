using System.Net;
using System.Security.Cryptography;
using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public sealed class ModelDownloaderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "GumikoTranscribeTests", Guid.NewGuid().ToString("N"));
    private readonly byte[] _payload = CreatePayload();
    private readonly FakeHandler _handler;
    private readonly FakeStore _store;
    private readonly ModelInfo _model;

    public ModelDownloaderTests()
    {
        _handler = new FakeHandler(_payload);
        _store = new FakeStore(_folder);
        _model = CreateModel(Convert.ToHexString(SHA256.HashData(_payload)).ToLowerInvariant());
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task Downloads_File()
    {
        await DownloadAsync(_model);

        Assert.Equal(_payload, File.ReadAllBytes(_store.GetPath(_model)));
        Assert.False(File.Exists(_store.PartialPath(_model)));
    }

    [Fact]
    public async Task Reports_Progress()
    {
        var reports = new List<DownloadProgress>();

        await DownloadAsync(_model, new SyncProgress(reports.Add));

        Assert.True(reports.Count > 1);
        Assert.Equal(new DownloadProgress(_payload.Length, _payload.Length), reports[^1]);
    }

    [Fact]
    public async Task Resumes_Partial_File()
    {
        WritePartial(_payload[..400]);

        await DownloadAsync(_model);

        Assert.Equal(400, _handler.RangeFrom);
        Assert.Equal(_payload, File.ReadAllBytes(_store.GetPath(_model)));
    }

    [Fact]
    public async Task Restarts_Without_Range()
    {
        WritePartial(new byte[400]);
        _handler.IgnoreRange = true;

        await DownloadAsync(_model);

        Assert.Equal(_payload, File.ReadAllBytes(_store.GetPath(_model)));
    }

    [Fact]
    public async Task Verifies_Complete_Partial()
    {
        WritePartial(_payload);

        await DownloadAsync(_model);

        Assert.Equal(0, _handler.Requests);
        Assert.Equal(_payload, File.ReadAllBytes(_store.GetPath(_model)));
    }

    [Fact]
    public async Task Rejects_Bad_Checksum()
    {
        var model = CreateModel(new string('0', 64));

        await Assert.ThrowsAsync<ModelChecksumException>(() => DownloadAsync(model));

        Assert.False(File.Exists(_store.PartialPath(model)));
        Assert.False(File.Exists(_store.GetPath(model)));
    }

    [Fact]
    public async Task Stops_Past_Size()
    {
        var model = _model with { SizeBytes = 250 };
        long served = 0;
        _handler.AfterRead = position => served = position;

        await Assert.ThrowsAsync<ModelChecksumException>(() => DownloadAsync(model));

        Assert.Equal(300, served);
    }

    [Fact]
    public async Task Fails_On_Server_Error()
    {
        WritePartial(_payload[..400]);
        _handler.Status = HttpStatusCode.InternalServerError;

        await Assert.ThrowsAsync<HttpRequestException>(() => DownloadAsync(_model));

        Assert.Equal(400, _store.GetPartialSize(_model));
    }

    [Fact]
    public async Task Keeps_Partial_On_Cancel()
    {
        using var cts = new CancellationTokenSource();
        _handler.AfterRead = served => { if (served >= 300) cts.Cancel(); };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => DownloadAsync(_model, token: cts.Token));

        Assert.InRange(_store.GetPartialSize(_model), 1, _payload.Length - 1);
        Assert.False(File.Exists(_store.GetPath(_model)));
    }

    private Task DownloadAsync(ModelInfo model, IProgress<DownloadProgress>? progress = null, CancellationToken token = default)
    {
        var downloader = new ModelDownloader(new HttpClient(_handler), _store);
        return downloader.DownloadAsync(model, progress, token);
    }

    private void WritePartial(byte[] bytes) => File.WriteAllBytes(_store.GetPartialPath(_model), bytes);

    private ModelInfo CreateModel(string sha256) =>
        new("test", "Test", "A test model.", "test.bin", new Uri("https://example.test/test.bin"), _payload.Length, sha256);

    private static byte[] CreatePayload()
    {
        var bytes = new byte[1000];
        new Random(42).NextBytes(bytes);
        return bytes;
    }

    private sealed class SyncProgress(Action<DownloadProgress> report) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value) => report(value);
    }

    private sealed class FakeStore(string folder) : IModelStore
    {
        public bool IsDownloaded(ModelInfo model) => File.Exists(GetPath(model));

        public long GetPartialSize(ModelInfo model)
        {
            var file = new FileInfo(PartialPath(model));
            return file.Exists ? file.Length : 0;
        }

        public string GetPath(ModelInfo model) => Path.Combine(folder, model.FileName);

        public string GetPartialPath(ModelInfo model)
        {
            Directory.CreateDirectory(folder);
            return PartialPath(model);
        }

        public string PartialPath(ModelInfo model) => GetPath(model) + ".partial";

        public void Promote(ModelInfo model) => File.Move(PartialPath(model), GetPath(model), overwrite: true);

        public void DeletePartial(ModelInfo model) => File.Delete(PartialPath(model));

        public void Delete(ModelInfo model)
        {
            File.Delete(GetPath(model));
            DeletePartial(model);
        }
    }

    /// <summary>Serves a byte array in small chunks and honours "Range: bytes=N-" unless told not to.</summary>
    private sealed class FakeHandler(byte[] payload) : HttpMessageHandler
    {
        public bool IgnoreRange { get; set; }
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public Action<long>? AfterRead { get; set; }
        public long? RangeFrom { get; private set; }
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            RangeFrom = request.Headers.Range?.Ranges.First().From;

            if (Status != HttpStatusCode.OK)
            {
                return Task.FromResult(new HttpResponseMessage(Status));
            }

            var from = IgnoreRange ? 0 : RangeFrom ?? 0;
            var response = new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
            {
                Content = new StreamContent(new ChunkedStream(payload[(int)from..], AfterRead)),
            };
            return Task.FromResult(response);
        }
    }

    private sealed class ChunkedStream(byte[] data, Action<long>? afterRead) : Stream
    {
        private const int ChunkSize = 100;
        private int _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var count = Math.Min(Math.Min(buffer.Length, ChunkSize), data.Length - _position);
            data.AsSpan(_position, count).CopyTo(buffer);
            _position += count;
            afterRead?.Invoke(_position);
            return count;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Read(buffer.Span));
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
