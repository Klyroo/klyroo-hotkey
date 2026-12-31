using System.Net;
using System.Text;
using Xunit;

namespace Klyroo.Hotkey.Tests;

public sealed class HotkeyDownloadTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("klyroo-hotkey-").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task DownloadToFileWritesTheWholeFileAndNothingElse()
    {
        var content = new byte[300_000];
        new Random(1).NextBytes(content);
        using var http = new HttpClient(new FakeHotkey(request =>
        {
            Assert.Equal("/v1/downloads/dl_1/content", request.RequestUri!.AbsolutePath);
            return FakeHotkey.Body(new MemoryStream(content));
        }));
        var path = Path.Combine(_folder, "dl_1.bin");

        await new HotkeyClient(http, "test-key").DownloadToFileAsync("dl_1", path, cancellationToken: Token);

        Assert.Equal(content, await File.ReadAllBytesAsync(path, Token));
        Assert.Equal([path], Directory.GetFileSystemEntries(_folder));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnInterruptedDownloadLeavesNoFileAndKeepsTheOldOne(bool existing)
    {
        var path = Path.Combine(_folder, "dl_1.bin");
        if (existing) await File.WriteAllTextAsync(path, "old", Token);
        string[]? during = null;
        using var http = new HttpClient(new FakeHotkey(_ =>
            FakeHotkey.Body(new InterruptedStream(new byte[200_000], () => during = Directory.GetFiles(_folder)))));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new HotkeyClient(http, "test-key").DownloadToFileAsync("dl_1", path, overwrite: true, Token));

        Assert.Equal(HttpRequestError.ResponseEnded, error.HttpRequestError);
        // The content went to another name in the same folder while the copy was running.
        Assert.Contains(during!, file => file != path && Path.GetExtension(file) == ".part");
        Assert.Equal(existing ? [path] : [], Directory.GetFiles(_folder));
        if (existing) Assert.Equal("old", await File.ReadAllTextAsync(path, Token));
    }

    [Fact]
    public async Task ABodyShorterThanItsContentLengthIsNotACompleteFile()
    {
        using var http = new HttpClient(new FakeHotkey(_ =>
        {
            var response = FakeHotkey.Body(new MemoryStream([1, 2, 3]));
            response.Content.Headers.ContentLength = 10;
            return response;
        }));
        var client = new HotkeyClient(http, "test-key");
        using var destination = new MemoryStream();

        await Assert.ThrowsAsync<HttpRequestException>(() => client.DownloadToFileAsync("dl_1", Path.Combine(_folder, "a"), cancellationToken: Token));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.CopyDownloadToAsync("dl_1", destination, Token));

        Assert.Empty(Directory.GetFiles(_folder));
        Assert.Equal(0, destination.Length);
    }

    [Fact]
    public async Task ACancelledDownloadLeavesNoFile()
    {
        using var cancellation = new CancellationTokenSource();
        using var http = new HttpClient(new FakeHotkey(_ => FakeHotkey.Body(new CancellingStream(cancellation))));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new HotkeyClient(http, "test-key")
            .DownloadToFileAsync("dl_1", Path.Combine(_folder, "dl_1.bin"), cancellationToken: cancellation.Token));

        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task AnExistingFileIsReplacedOnlyWhenAsked()
    {
        var path = Path.Combine(_folder, "dl_1.bin");
        await File.WriteAllTextAsync(path, "a longer old content", Token);
        var calls = 0;
        using var http = new HttpClient(new FakeHotkey(_ =>
        {
            calls++;
            return FakeHotkey.Body(new MemoryStream("new"u8.ToArray()));
        }));
        var client = new HotkeyClient(http, "test-key");

        await Assert.ThrowsAsync<IOException>(() => client.DownloadToFileAsync("dl_1", path, cancellationToken: Token));
        Assert.Equal(0, calls);
        Assert.Equal("a longer old content", await File.ReadAllTextAsync(path, Token));

        await client.DownloadToFileAsync("dl_1", path, overwrite: true, Token);
        Assert.Equal("new", await File.ReadAllTextAsync(path, Token));
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task ARefusedDownloadLeavesNoFile()
    {
        using var http = new HttpClient(new FakeHotkey(_ => FakeHotkey.Json("""{"error":{"code":"not_found"}}""", HttpStatusCode.NotFound)));

        await Assert.ThrowsAsync<HotkeyException>(() =>
            new HotkeyClient(http, "test-key").DownloadToFileAsync("dl_1", Path.Combine(_folder, "a"), cancellationToken: Token));

        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task APathThatCannotBeWrittenIsReportedBeforeAnyRequest()
    {
        using var http = new HttpClient(new FakeHotkey(_ => throw new InvalidOperationException("Must not send")));
        var client = new HotkeyClient(http, "test-key");

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => client.DownloadToFileAsync("dl_1", Path.Combine(_folder, "missing", "a"), cancellationToken: Token));
        await Assert.ThrowsAsync<ArgumentException>(() => client.DownloadToFileAsync("dl_1", _folder + Path.DirectorySeparatorChar, cancellationToken: Token));
        await Assert.ThrowsAsync<ArgumentException>(() => client.DownloadToFileAsync("dl_1", " ", cancellationToken: Token));
    }

    [Fact]
    public async Task UsageCsvIsExportedToAFileInOneStep()
    {
        var fail = true;
        using var http = new HttpClient(new FakeHotkey(request =>
        {
            Assert.Equal("text/csv", request.Headers.Accept.ToString());
            Assert.Equal("?from=2026-11-01&to=2026-11-30&group_by=external_id", request.RequestUri!.Query);
            var csv = "external_id,asks\nuser_1,2\n"u8.ToArray();
            return FakeHotkey.Body(fail ? new InterruptedStream(csv) : new MemoryStream(csv));
        }));
        var client = new HotkeyClient(http, "test-key");
        var path = Path.Combine(_folder, "usage.csv");
        Task Export() => client.ExportUsageCsvToFileAsync(path, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), groupByExternalId: true, cancellationToken: Token);

        await Assert.ThrowsAsync<HttpRequestException>(Export);
        Assert.Empty(Directory.GetFiles(_folder));

        fail = false;
        await Export();
        Assert.Equal("external_id,asks\nuser_1,2\n", await File.ReadAllTextAsync(path, Token));
    }

    [Fact]
    public async Task AFailedCopyGivesASeekableStreamItsLengthAndPositionBack()
    {
        using var http = new HttpClient(new FakeHotkey(_ => FakeHotkey.Body(new InterruptedStream("partial"u8.ToArray()))));
        var client = new HotkeyClient(http, "test-key");
        using var memory = new MemoryStream();
        memory.Write("header\n"u8);
        var path = Path.Combine(_folder, "log");
        await File.WriteAllTextAsync(path, "header\n", Token);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.CopyDownloadToAsync("dl_1", memory, Token));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.CopyUsageCsvToAsync(memory, cancellationToken: Token));
        await using (var append = new FileStream(path, FileMode.Append))
            await Assert.ThrowsAsync<HttpRequestException>(() => client.CopyDownloadToAsync("dl_1", append, Token));

        Assert.Equal("header\n", Encoding.UTF8.GetString(memory.ToArray()));
        Assert.Equal(7, memory.Position);
        Assert.Equal("header\n", await File.ReadAllTextAsync(path, Token));
    }

    [Fact]
    public async Task AFailedCopyToAStreamThatCannotSeekReportsTheOriginalError()
    {
        using var http = new HttpClient(new FakeHotkey(_ => FakeHotkey.Body(new InterruptedStream("partial"u8.ToArray()))));
        using var destination = new ForwardOnlyStream();

        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new HotkeyClient(http, "test-key").CopyDownloadToAsync("dl_1", destination, Token));

        Assert.Equal(HttpRequestError.ResponseEnded, error.HttpRequestError);
        Assert.Equal("partial"u8.ToArray(), destination.ToArray());
    }

    [Fact]
    public async Task AnOpenedDownloadGivesItsMetadataAndReleasesTheResponse()
    {
        var body = new TrackedStream("report"u8.ToArray());
        using var http = new HttpClient(new FakeHotkey(request => request.RequestUri!.AbsolutePath switch
        {
            "/v1/downloads/dl_1" => FakeHotkey.Json("""{"id":"dl_1","name":"report.pdf","media_type":"application/pdf","size_bytes":6,"state":"ready"}"""),
            "/v1/downloads/dl_1/content" => FakeHotkey.Body(body),
            var path => throw new InvalidOperationException(path)
        }));

        var download = await new HotkeyClient(http, "test-key").OpenDownloadStreamAsync("dl_1", Token);
        Assert.Equal("report.pdf", download.Download.Name);
        Assert.Equal("application/pdf", download.Download.MediaType);
        Assert.False(body.IsDisposed);
        using (var reader = new StreamReader(download))
            Assert.Equal("report", await reader.ReadToEndAsync(Token));

        Assert.True(body.IsDisposed);
        Assert.False(download.CanSeek);
        Assert.False(download.CanWrite);
        Assert.Throws<NotSupportedException>(() => download.Length);
    }

    [Fact]
    public async Task AnOpenedDownloadThatEndsEarlyThrowsInsteadOfLookingComplete()
    {
        using var http = new HttpClient(new FakeHotkey(request =>
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith("/content", StringComparison.Ordinal))
                return FakeHotkey.Json("""{"id":"dl_1","name":"report.pdf","state":"ready"}""");
            var response = FakeHotkey.Body(new MemoryStream([1, 2, 3]));
            response.Content.Headers.ContentLength = 4;
            return response;
        }));

        await using var download = await new HotkeyClient(http, "test-key").OpenDownloadStreamAsync("dl_1", Token);

        await Assert.ThrowsAsync<HttpIOException>(() => download.CopyToAsync(Stream.Null, Token));
    }

    private sealed class TrackedStream(byte[] data) : MemoryStream(data)
    {
        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class ForwardOnlyStream : MemoryStream
    {
        public override bool CanSeek => false;
    }

    private sealed class CancellingStream(CancellationTokenSource cancellation) : MemoryStream(new byte[100_000])
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            await cancellation.CancelAsync();
            return read;
        }
    }
}
