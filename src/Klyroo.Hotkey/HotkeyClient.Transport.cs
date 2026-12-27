using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Klyroo.Hotkey;

public sealed partial class HotkeyClient
{
    private const int MaxErrorBodyBytes = 64 * 1024;
    private static readonly Uri Api = new("https://console.hotkey.so/v1/");

    private readonly HttpClient _http;
    private readonly AuthenticationHeaderValue _authorization;
    private long _maxResponseBytes = 16 * 1024 * 1024;

    /// <summary>Creates a client that sends its requests through <paramref name="http"/>.</summary>
    /// <param name="http">The HTTP client to send requests with. The caller owns it: <see cref="HotkeyClient"/> does not dispose it. Use <see cref="HotkeyServiceCollectionExtensions.AddKlyrooHotkey"/> to get one configured for Hotkey.</param>
    /// <param name="apiKey">The workspace or browser-scoped API key, sent as <c>Authorization: Bearer</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="http"/> or <paramref name="apiKey"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="apiKey"/> is blank or contains a character that is not printable ASCII.</exception>
    public HotkeyClient(HttpClient http, string apiKey)
    {
        ArgumentNullException.ThrowIfNull(http);
        ValidateHeaderToken(apiKey, nameof(apiKey));
        _http = http;
        _authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    }

    /// <summary>Gets or sets the largest successful JSON response body the client reads, in bytes. The default is 16 MiB.</summary>
    /// <value>A positive number of bytes, counted after decompression.</value>
    /// <remarks>
    /// A response whose <c>Content-Length</c> is larger is rejected before it is read; a body without a length is counted as it is read.
    /// Either way the call throws <see cref="InvalidDataException"/>. Error bodies have their own 64 KiB limit, and
    /// <see cref="CopyDownloadToAsync"/> and <see cref="CopyUsageCsvToAsync"/> stream into your destination without this limit.
    /// Set it before you share the client between threads.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
    public long MaxResponseBytes
    {
        get => _maxResponseBytes;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _maxResponseBytes = value;
        }
    }

    private static byte[] Serialize<TBody>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo) =>
        JsonSerializer.SerializeToUtf8Bytes(body, bodyTypeInfo);

    private Task<T> GetAsync<T>(string path, JsonTypeInfo<T> responseTypeInfo, CancellationToken cancellationToken) =>
        ReadAsync(HttpMethod.Get, path, null, null, responseTypeInfo, cancellationToken);

    private Task<TResponse> MutateAsync<TBody, TResponse>(
        HttpMethod method,
        string path,
        TBody body,
        JsonTypeInfo<TBody> bodyTypeInfo,
        JsonTypeInfo<TResponse> responseTypeInfo,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (idempotencyKey is not null)
            ValidateHeaderToken(idempotencyKey, nameof(idempotencyKey));
        return ReadAsync(method, path, Serialize(body, bodyTypeInfo), idempotencyKey ?? Guid.NewGuid().ToString("N"), responseTypeInfo, cancellationToken);
    }

    private Task<TResponse> MutateEmptyAsync<TResponse>(
        HttpMethod method,
        string path,
        JsonTypeInfo<TResponse> responseTypeInfo,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (idempotencyKey is not null)
            ValidateHeaderToken(idempotencyKey, nameof(idempotencyKey));
        return ReadAsync(method, path, null, idempotencyKey ?? Guid.NewGuid().ToString("N"), responseTypeInfo, cancellationToken);
    }

    private async Task<T> ReadAsync<T>(HttpMethod method, string path, byte[]? payload, string? idempotencyKey, JsonTypeInfo<T> responseTypeInfo, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(method, path, payload, idempotencyKey, "application/json", cancellationToken).ConfigureAwait(false);
        var limit = _maxResponseBytes;
        if (response.Content.Headers.ContentLength > limit)
            throw ResponseTooLarge(limit);

        // A chunked or decompressed body has no length to check up front, so count the bytes as they are read.
        var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var bounded = new StreamContent(new BoundedReadStream(body, limit));
        bounded.Headers.ContentType = response.Content.Headers.ContentType;
        return await bounded.ReadFromJsonAsync(responseTypeInfo, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException("Hotkey returned an empty JSON result.");
    }

    private static InvalidDataException ResponseTooLarge(long limit) =>
        new($"Hotkey returned a JSON response larger than MaxResponseBytes ({limit} bytes).");

    private async Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(HttpMethod.Delete, path, null, null, "application/json", cancellationToken).ConfigureAwait(false);
    }

    private async Task CopyToAsync(string path, Stream destination, string accept, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
            throw new ArgumentException("The destination stream must be writable.", nameof(destination));
        using var response = await SendAsync(HttpMethod.Get, path, null, null, accept, cancellationToken).ConfigureAwait(false);
        await response.Content.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, byte[]? payload, string? idempotencyKey, string accept, CancellationToken cancellationToken)
    {
        // Freeze the body: Hotkey compares the bytes when an idempotency key is replayed.
        var mayRetry = method == HttpMethod.Get || idempotencyKey is not null;
        for (var attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(method, new Uri(Api, path));
            request.Headers.Authorization = _authorization;
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
            if (idempotencyKey is not null)
                request.Headers.Add("Idempotency-Key", idempotencyKey);
            if (payload is not null)
            {
                request.Content = new ByteArrayContent(payload);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException error) when (mayRetry && attempt < 2 &&
                error.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.ResponseEnded)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250 * (attempt + 1)), cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (response.IsSuccessStatusCode)
                return response;

            HotkeyException errorResponse;
            using (response)
                errorResponse = await ReadErrorAsync(response, cancellationToken).ConfigureAwait(false);

            var retryable = (int)errorResponse.StatusCode! is 429 or 500 or 502 or 503 or 504
                || errorResponse.Code == "idempotency_key_in_use";
            var delay = errorResponse.RetryAfter ?? TimeSpan.FromSeconds(attempt + 1);
            if (!mayRetry || attempt >= 2 || !retryable || delay > TimeSpan.FromSeconds(30))
                throw errorResponse;
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<HotkeyException> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var retryAfter = response.Headers.RetryAfter?.Delta;
        if (response.Headers.RetryAfter?.Date is { } date)
            retryAfter = date - DateTimeOffset.UtcNow;

        string? requestId = response.Headers.TryGetValues("Request-Id", out var values) ? values.FirstOrDefault() : null;
        string? code = null;
        string? browser = null;
        try
        {
            var raw = await ReadBoundedBytesAsync(response.Content, MaxErrorBodyBytes, cancellationToken).ConfigureAwait(false);
            if (raw is { Length: > 0 })
            {
                using var doc = JsonDocument.Parse(raw);
                var body = doc.RootElement;
                if (body.ValueKind == JsonValueKind.Object && body.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
                {
                    code = ReadString(error, "code");
                    requestId ??= ReadString(error, "request_id");
                    browser = ReadString(error, "browser");
                    if (retryAfter is null && error.TryGetProperty("retry_after", out var retry)
                        && retry.ValueKind == JsonValueKind.Number && retry.TryGetInt32(out var seconds) && seconds >= 0)
                        retryAfter = TimeSpan.FromSeconds(seconds);
                }
            }
        }
        catch (JsonException)
        {
            // An intermediary can send plain text or HTML. Preserve the HTTP status and request ID.
        }
        if (retryAfter < TimeSpan.Zero)
            retryAfter = TimeSpan.Zero;
        return new HotkeyException(response.StatusCode, code, requestId, retryAfter, browser);
    }

    private static async Task<byte[]?> ReadBoundedBytesAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength is { } len && len > maxBytes)
            return null;
        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[4096];
        var total = 0;
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                return buffer.ToArray();
            total += read;
            if (total > maxBytes)
                return null;
            buffer.Write(chunk, 0, read);
        }
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private Task<HotkeyPage<T>> ListAsync<T>(string route, int? limit, string? after, JsonTypeInfo<HotkeyPage<T>> pageTypeInfo, CancellationToken cancellationToken, params (string, string?)[] filters) =>
        GetAsync(Query(route, [.. filters, .. PageQuery(limit, after)]), pageTypeInfo, cancellationToken);

    private static (string, string?)[] PageQuery(int? limit, string? after)
    {
        if (limit is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(limit));
        return [("limit", limit?.ToString(CultureInfo.InvariantCulture)), ("starting_after", after)];
    }

    private static string Query(string route, (string Name, string? Value)[] filters)
    {
        var query = string.Join("&", filters.Where(filter => filter.Value is not null)
            .Select(filter => $"{Uri.EscapeDataString(filter.Name)}={Uri.EscapeDataString(filter.Value!)}"));
        return query.Length == 0 ? route : $"{route}?{query}";
    }

    private static string Id(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (value.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('_' or '-')))
            throw new ArgumentException("Invalid Hotkey resource ID.", nameof(value));
        return value;
    }

    private static void ValidateHeaderToken(string value, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        foreach (var c in value)
        {
            // HTTP sends header values as ASCII: anything else would fail only when the request is sent.
            if (c is < '!' or > '~')
                throw new ArgumentException("Header token must be printable ASCII, without whitespace or control characters.", paramName);
        }
    }

    // Counts the bytes read from a response body and throws once they pass the limit.
    private sealed class BoundedReadStream(Stream inner, long limit) : Stream
    {
        private long _total;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

        public override int Read(Span<byte> buffer) => Count(inner.Read(buffer));

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Count(await inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).ConfigureAwait(false));

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Count(await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                inner.Dispose();
            base.Dispose(disposing);
        }

        private int Count(int read)
        {
            _total += read;
            return _total > limit ? throw ResponseTooLarge(limit) : read;
        }
    }
}
