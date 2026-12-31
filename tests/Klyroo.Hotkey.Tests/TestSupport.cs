using System.Net;
using System.Text;

namespace Klyroo.Hotkey.Tests;

/// <summary>Answers requests in memory: no test calls Hotkey.</summary>
internal sealed class FakeHotkey(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public FakeHotkey(Func<HttpRequestMessage, HttpResponseMessage> respond) : this((request, _) => Task.FromResult(respond(request)))
    {
    }

    public static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Body(Stream body) => new(HttpStatusCode.OK) { Content = new StreamContent(body) };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        respond(request, cancellationToken);
}

/// <summary>A response body that gives some bytes, then loses the connection.</summary>
internal sealed class InterruptedStream(byte[] data, Action? beforeEnd = null) : MemoryStream(data)
{
    public override bool CanSeek => false;

    public override int Read(Span<byte> buffer)
    {
        var read = base.Read(buffer);
        if (read > 0) return read;
        beforeEnd?.Invoke();
        throw new HttpIOException(HttpRequestError.ResponseEnded, "Connection lost.");
    }

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        try
        {
            return new(Read(buffer.Span));
        }
        catch (Exception error)
        {
            return ValueTask.FromException<int>(error);
        }
    }
}

/// <summary>A clock that stands still, ends every delay at once and records its length.</summary>
internal sealed class InstantTime : TimeProvider
{
    public List<TimeSpan> Delays { get; } = [];

    public DateTimeOffset Now { get; init; } = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        lock (Delays) Delays.Add(dueTime);
        return base.CreateTimer(callback, state, TimeSpan.Zero, period);
    }
}
