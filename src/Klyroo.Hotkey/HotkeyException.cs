using System.Net;

namespace Klyroo.Hotkey;

public sealed class HotkeyException : HttpRequestException
{
    internal HotkeyException(HttpStatusCode status, string? code, string? requestId, TimeSpan? retryAfter, string? existingBrowserId)
        : base($"Hotkey returned HTTP {(int)status} ({code ?? "unknown_error"}).", null, status)
    {
        Code = code;
        RequestId = requestId;
        RetryAfter = retryAfter;
        ExistingBrowserId = existingBrowserId;
    }

    public string? Code { get; }
    public string? RequestId { get; }
    public TimeSpan? RetryAfter { get; }
    public string? ExistingBrowserId { get; }
}
