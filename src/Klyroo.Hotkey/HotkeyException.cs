using System.Net;

namespace Klyroo.Hotkey;

/// <summary>The exception thrown when Hotkey answers with an error status, after any retries.</summary>
/// <remarks>
/// <see cref="HttpRequestException.StatusCode"/> holds the HTTP status. The other properties come from the response headers and from the
/// <c>error</c> object of the JSON body, when Hotkey sent one; the client reads at most 64 KiB of an error body.
/// </remarks>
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

    /// <summary>Gets the error code from the body (<c>error.code</c>), such as <c>browser_exists</c> or <c>idempotency_key_in_use</c>, or null.</summary>
    public string? Code { get; }

    /// <summary>Gets the request ID from the <c>Request-Id</c> header, or else from the body (<c>error.request_id</c>), or null.</summary>
    public string? RequestId { get; }

    /// <summary>Gets the delay Hotkey asked for before a retry, from the <c>Retry-After</c> header or the body (<c>error.retry_after</c>), or null. Never negative.</summary>
    /// <remarks>The client waits for delays of up to <see cref="HotkeyClientOptions.MaxRetryDelay"/> itself, 30 seconds by default. A longer delay is returned here so a job queue can reschedule the work.</remarks>
    public TimeSpan? RetryAfter { get; }

    /// <summary>Gets the ID of the existing browser sent with a <c>409 browser_exists</c> conflict (<c>error.browser</c>), or null.</summary>
    public string? ExistingBrowserId { get; }
}
