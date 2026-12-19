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

    /// <summary>
    /// Gets the machine-readable Hotkey error code, when available.
    /// </summary>
    public string? Code { get; }
    /// <summary>
    /// Gets the Hotkey request identifier, when available.
    /// </summary>
    public string? RequestId { get; }
    /// <summary>
    /// Gets the requested delay before retrying, when available.
    /// </summary>
    public TimeSpan? RetryAfter { get; }
    /// <summary>
    /// Gets the ID of the existing browser when a browser_exists conflict occurs.
    /// </summary>
    public string? ExistingBrowserId { get; }
}
