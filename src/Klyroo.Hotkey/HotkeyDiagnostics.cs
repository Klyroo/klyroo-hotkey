using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Net;
using Microsoft.Extensions.Logging;

namespace Klyroo.Hotkey;

/// <summary>The names to listen to, to trace and measure the calls of <see cref="HotkeyClient"/>, for example with OpenTelemetry.</summary>
/// <remarks>
/// <para>Nothing is recorded, timed or allocated for a trace or a metric that nobody listens to.</para>
/// <para>
/// Traces, metrics and logs name the operation, the HTTP status, the kind of error, the number of retries, and, for a failure, the error code and
/// the request ID Hotkey sent. They never hold a key, a link, a token, an ID of a resource or of a user, an address, or the content of a request, an answer or an exception message.
/// </para>
/// </remarks>
public static class HotkeyDiagnostics
{
    /// <summary>The name of the <see cref="ActivitySource"/>: one activity per operation, with its retries.</summary>
    public const string ActivitySourceName = "Klyroo.Hotkey";

    /// <summary>The name of the <see cref="Meter"/>, with <c>hotkey.client.operation.duration</c> (seconds) and <c>hotkey.client.retries</c>.</summary>
    public const string MeterName = "Klyroo.Hotkey";
}

// One operation of the client, from the first attempt to the end of the answer. A struct, so that a call nobody listens to allocates nothing for it.
internal readonly struct HotkeyCall
{
    private static readonly ActivitySource Source = new(HotkeyDiagnostics.ActivitySourceName);
    private static readonly Meter Meter = new(HotkeyDiagnostics.MeterName);

    private static readonly Histogram<double> Duration = Meter.CreateHistogram(
        "hotkey.client.operation.duration", "s", "The time an operation took, with its retries and the reading of the answer.", tags: null,
        new InstrumentAdvice<double> { HistogramBucketBoundaries = [0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30, 60, 120] });

    private static readonly Counter<long> Retries = Meter.CreateCounter<long>(
        "hotkey.client.retries", "{retry}", "The number of requests sent again after a passing fault.");

    private readonly string _method;
    private readonly ILogger _logger;
    private readonly Activity? _activity;
    private readonly long _started;

    private HotkeyCall(string method, ILogger logger)
    {
        _method = method;
        _logger = logger;
        if (Source.HasListeners() && Source.StartActivity($"Hotkey {Operation}") is { } activity)
            _activity = activity.SetTag("hotkey.operation", Operation);
        if (Duration.Enabled || logger.IsEnabled(LogLevel.Debug))
            _started = Stopwatch.GetTimestamp();
    }

    // "GetBrowserAsync" is reported as "GetBrowser".
    private string Operation => _method.EndsWith("Async", StringComparison.Ordinal) ? _method[..^5] : _method;

    public static HotkeyCall Start(string method, ILogger logger) => new(method, logger);

    public void Retrying(Exception error, int retry, int maxRetries, TimeSpan delay)
    {
        _activity?.SetTag("http.request.resend_count", retry);
        if (Retries.Enabled)
            Retries.Add(1, new("hotkey.operation", Operation), new("error.type", ErrorType(error)));
        if (_logger.IsEnabled(LogLevel.Information))
            HotkeyLog.Retrying(_logger, Operation, ErrorType(error), retry, maxRetries, (long)delay.TotalMilliseconds);
    }

    public void Succeeded(HttpStatusCode status)
    {
        _activity?.SetTag("http.response.status_code", (int)status);
        if (Duration.Enabled)
            Duration.Record(Elapsed.TotalSeconds, new("hotkey.operation", Operation), new("http.response.status_code", (int)status));
        if (_logger.IsEnabled(LogLevel.Debug))
            HotkeyLog.Succeeded(_logger, Operation, (int)status, (long)Elapsed.TotalMilliseconds);
        _activity?.Dispose();
    }

    public void Failed(Exception error, CancellationToken cancellationToken)
    {
        // The message and the stack of the exception stay out: a JsonException can quote a metadata key, an HttpRequestException a host.
        var answer = error as HotkeyException;
        if (_activity is not null)
        {
            if (answer is not null)
                _activity.SetTag("http.response.status_code", (int)answer.StatusCode!)
                    .SetTag("hotkey.error_code", Safe(answer.Code))
                    .SetTag("hotkey.request_id", Safe(answer.RequestId));
            _activity.SetTag("error.type", ErrorType(error)).SetStatus(ActivityStatusCode.Error);
        }
        if (Duration.Enabled)
        {
            var tags = new TagList { { "hotkey.operation", Operation }, { "error.type", ErrorType(error) } };
            if (answer is not null)
                tags.Add("http.response.status_code", (int)answer.StatusCode!);
            Duration.Record(Elapsed.TotalSeconds, tags);
        }
        // GetOrCreateBrowserAsync expects this conflict, and a caller who cancels knows it.
        var level = answer?.Code == "browser_exists" || cancellationToken.IsCancellationRequested ? LogLevel.Debug : LogLevel.Warning;
        if (_logger.IsEnabled(level))
            HotkeyLog.Failed(_logger, level, Operation, ErrorType(error), Safe(answer?.Code), Safe(answer?.RequestId));
        _activity?.Dispose();
    }

    private TimeSpan Elapsed => _started == 0 ? TimeSpan.Zero : Stopwatch.GetElapsedTime(_started);

    private static string ErrorType(Exception error) => error is HotkeyException { StatusCode: { } status }
        ? ((int)status).ToString(CultureInfo.InvariantCulture)
        : error.GetType().FullName!;

    // Both values come from the answer: keep only what looks like a code or an ID, so that an answer cannot write text into your logs.
    private static string? Safe(string? value) =>
        value is { Length: > 0 and <= 128 } && value.All(static c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-') ? value : null;
}

internal static partial class HotkeyLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Debug, Message = "Hotkey {Operation} succeeded with HTTP {StatusCode} in {ElapsedMilliseconds} ms.")]
    public static partial void Succeeded(ILogger logger, string operation, int statusCode, long elapsedMilliseconds);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Hotkey {Operation} failed ({ErrorType}). Retry {Retry} of {MaxRetries} in {DelayMilliseconds} ms.")]
    public static partial void Retrying(ILogger logger, string operation, string errorType, int retry, int maxRetries, long delayMilliseconds);

    [LoggerMessage(EventId = 3, Message = "Hotkey {Operation} failed ({ErrorType}). Error code: {ErrorCode}, request ID: {RequestId}.")]
    public static partial void Failed(ILogger logger, LogLevel level, string operation, string errorType, string? errorCode, string? requestId);
}
