namespace Klyroo.Hotkey;

/// <summary>The content of a download, read as it arrives, with its metadata. Returned by <see cref="HotkeyClient.OpenDownloadStreamAsync"/>.</summary>
/// <remarks>
/// A read-only stream that cannot seek. Dispose it to release the connection. A body that ends before its announced length throws an
/// <see cref="IOException"/> instead of looking complete.
/// </remarks>
public sealed class HotkeyDownloadStream : Stream
{
    private readonly Stream _body;
    private readonly HttpResponseMessage _response;

    internal HotkeyDownloadStream(HotkeyDownload download, Stream body, HttpResponseMessage response)
    {
        Download = download;
        _body = body;
        _response = response;
    }

    /// <summary>Gets the metadata of the download: its name, media type and size.</summary>
    public HotkeyDownload Download { get; }

    /// <inheritdoc />
    public override bool CanRead => _body.CanRead;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <summary>Not supported. Read <see cref="HotkeyDownload.SizeBytes"/> of <see cref="Download"/>.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override long Length => throw new NotSupportedException();

    /// <summary>Not supported.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => _body.Read(buffer, offset, count);

    /// <inheritdoc />
    public override int Read(Span<byte> buffer) => _body.Read(buffer);

    /// <inheritdoc />
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        _body.ReadAsync(buffer, offset, count, cancellationToken);

    /// <inheritdoc />
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        _body.ReadAsync(buffer, cancellationToken);

    /// <summary>Does nothing: the stream is read-only.</summary>
    public override void Flush()
    {
    }

    /// <summary>Not supported.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <summary>Not supported.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <summary>Not supported.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <summary>Closes the content and releases the connection.</summary>
    /// <param name="disposing">True when called from <see cref="Stream.Dispose()"/>.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _body.Dispose();
            _response.Dispose();
        }
        base.Dispose(disposing);
    }
}
