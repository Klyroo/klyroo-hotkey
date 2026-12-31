using System.Buffers;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Klyroo.Hotkey;

public sealed partial class HotkeyClient
{
    private const int MaxErrorBodyBytes = 64 * 1024;
    private const int CopyBufferBytes = 80 * 1024;
    internal static readonly Uri DefaultBaseAddress = new("https://console.hotkey.so/v1/");

    private readonly HttpClient _http;
    private readonly AuthenticationHeaderValue _authorization;
    private readonly Uri _baseAddress;
    private readonly int _maxRetries;
    private readonly TimeSpan _maxRetryDelay;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private long _maxResponseBytes;

    /// <summary>Creates a client that sends its requests through <paramref name="http"/>, with the default settings.</summary>
    /// <param name="http">The HTTP client to send requests with. The caller owns it: <see cref="HotkeyClient"/> does not dispose it. Use <see cref="HotkeyServiceCollectionExtensions.AddKlyrooHotkey(Microsoft.Extensions.DependencyInjection.IServiceCollection, Func{IServiceProvider, string})"/> to get one configured for Hotkey.</param>
    /// <param name="apiKey">The workspace or browser-scoped API key, sent as <c>Authorization: Bearer</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="http"/> or <paramref name="apiKey"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="apiKey"/> is blank or contains a character that is not printable ASCII.</exception>
    public HotkeyClient(HttpClient http, string apiKey)
        : this(http, apiKey, new HotkeyClientOptions())
    {
    }

    /// <summary>Creates a client that sends its requests through <paramref name="http"/>, with your settings.</summary>
    /// <param name="http">The HTTP client to send requests with. The caller owns it: <see cref="HotkeyClient"/> does not dispose it. Its own <see cref="HttpClient.BaseAddress"/> is not used.</param>
    /// <param name="apiKey">The workspace or browser-scoped API key, sent as <c>Authorization: Bearer</c>.</param>
    /// <param name="options">The address of the API, the retries, the clock and the size limit. The values are copied.</param>
    /// <param name="logger">Receives the retries, the failures and, at the debug level, the successes. See <see cref="HotkeyDiagnostics"/> for what is written. When null, nothing is logged.</param>
    /// <exception cref="ArgumentNullException"><paramref name="http"/>, <paramref name="apiKey"/> or <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="apiKey"/> is blank or contains a character that is not printable ASCII, or <see cref="HotkeyClientOptions.BaseAddress"/> is not an address the key may be sent to.</exception>
    public HotkeyClient(HttpClient http, string apiKey, HotkeyClientOptions options, ILogger<HotkeyClient>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        ValidateHeaderToken(apiKey, nameof(apiKey));
        ArgumentNullException.ThrowIfNull(options);
        _baseAddress = CheckBaseAddress(options.BaseAddress, options.AllowInsecureBaseAddress);
        _maxRetries = options.MaxRetries;
        _maxRetryDelay = options.MaxRetryDelay;
        _maxResponseBytes = options.MaxResponseBytes;
        _time = options.TimeProvider;
        _logger = logger ?? NullLogger<HotkeyClient>.Instance;
        _http = http;
        _authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    }

    /// <summary>Gets or sets the largest successful JSON response body the client reads, in bytes. The default is 16 MiB.</summary>
    /// <value>A positive number of bytes, counted after decompression.</value>
    /// <remarks>
    /// A response whose <c>Content-Length</c> is larger is rejected before it is read; a body without a length is counted as it is read.
    /// Either way the call throws <see cref="InvalidDataException"/>. Error bodies have their own 64 KiB limit, and
    /// downloads and CSV exports are streamed without this limit.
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

    private static Uri CheckBaseAddress(Uri? address, bool allowInsecure)
    {
        if (address is not { IsAbsoluteUri: true } || (address.Scheme != "https" && address.Scheme != "http")
            || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
            throw new ArgumentException("The base address must be an absolute HTTPS address without credentials, query or fragment.", "options");
        if (address.Scheme == "http" && !address.IsLoopback && !allowInsecure)
            throw new ArgumentException("The base address would send the API key over plain HTTP. Use HTTPS, or set AllowInsecureBaseAddress.", "options");
        // Without a final slash, the last segment would be replaced by the path of the request.
        return address.AbsolutePath.EndsWith('/') ? address : new Uri(address.AbsoluteUri + "/");
    }

    private static byte[] Serialize<TBody>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo) =>
        JsonSerializer.SerializeToUtf8Bytes(body, bodyTypeInfo);

    private Task<T> GetAsync<T>(string path, JsonTypeInfo<T> responseTypeInfo, CancellationToken cancellationToken, [CallerMemberName] string operation = "") =>
        ReadAsync(HttpMethod.Get, path, null, null, responseTypeInfo, cancellationToken, operation);

    private Task<TResponse> MutateAsync<TBody, TResponse>(
        HttpMethod method,
        string path,
        TBody body,
        JsonTypeInfo<TBody> bodyTypeInfo,
        JsonTypeInfo<TResponse> responseTypeInfo,
        string? idempotencyKey,
        CancellationToken cancellationToken,
        [CallerMemberName] string operation = "")
    {
        if (idempotencyKey is not null)
            ValidateHeaderToken(idempotencyKey, nameof(idempotencyKey));
        return ReadAsync(method, path, Serialize(body, bodyTypeInfo), idempotencyKey ?? Guid.NewGuid().ToString("N"), responseTypeInfo, cancellationToken, operation);
    }

    private Task<TResponse> MutateEmptyAsync<TResponse>(
        HttpMethod method,
        string path,
        JsonTypeInfo<TResponse> responseTypeInfo,
        string? idempotencyKey,
        CancellationToken cancellationToken,
        [CallerMemberName] string operation = "")
    {
        if (idempotencyKey is not null)
            ValidateHeaderToken(idempotencyKey, nameof(idempotencyKey));
        return ReadAsync(method, path, null, idempotencyKey ?? Guid.NewGuid().ToString("N"), responseTypeInfo, cancellationToken, operation);
    }

    private async Task<T> ReadAsync<T>(HttpMethod method, string path, byte[]? payload, string? idempotencyKey, JsonTypeInfo<T> responseTypeInfo, CancellationToken cancellationToken, [CallerMemberName] string operation = "")
    {
        var call = HotkeyCall.Start(operation, _logger);
        try
        {
            using var response = await SendAsync(call, method, path, payload, idempotencyKey, "application/json", cancellationToken).ConfigureAwait(false);
            var limit = _maxResponseBytes;
            if (response.Content.Headers.ContentLength > limit)
                throw ResponseTooLarge(limit);

            // A chunked or decompressed body has no length to check up front, so count the bytes as they are read.
            var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var bounded = new StreamContent(new ResponseStream(body, limit, null));
            bounded.Headers.ContentType = response.Content.Headers.ContentType;
            var result = await bounded.ReadFromJsonAsync(responseTypeInfo, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidDataException("Hotkey returned an empty JSON result.");
            call.Succeeded(response.StatusCode);
            return result;
        }
        catch (Exception error)
        {
            call.Failed(error, cancellationToken);
            throw;
        }
    }

    private static InvalidDataException ResponseTooLarge(long limit) =>
        new($"Hotkey returned a JSON response larger than MaxResponseBytes ({limit} bytes).");

    private async Task DeleteAsync(string path, CancellationToken cancellationToken, [CallerMemberName] string operation = "")
    {
        var call = HotkeyCall.Start(operation, _logger);
        try
        {
            using var response = await SendAsync(call, HttpMethod.Delete, path, null, null, "application/json", cancellationToken).ConfigureAwait(false);
            call.Succeeded(response.StatusCode);
        }
        catch (Exception error)
        {
            call.Failed(error, cancellationToken);
            throw;
        }
    }

    private async Task CopyToAsync(string path, Stream destination, string accept, CancellationToken cancellationToken, [CallerMemberName] string operation = "")
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
            throw new ArgumentException("The destination stream must be writable.", nameof(destination));
        var canRollBack = destination.CanSeek;
        var (length, position) = canRollBack ? (destination.Length, destination.Position) : default;
        try
        {
            await CopyBodyAsync(path, destination, accept, operation, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            if (canRollBack)
                RollBack(destination, length, position);
            // HttpContent.CopyToAsync reports an error of the destination this way too.
            if (error is IOException or ObjectDisposedException)
                throw new HttpRequestException("The response could not be copied to the destination stream.", error);
            throw;
        }
    }

    private async Task SaveToFileAsync(string route, string path, bool overwrite, string accept, CancellationToken cancellationToken, [CallerMemberName] string operation = "")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var file = Path.GetFullPath(path);
        if (Path.GetFileName(file).Length == 0)
            throw new ArgumentException("The path must name a file.", nameof(path));
        if (!overwrite && File.Exists(file))
            throw new IOException($"The file '{file}' already exists.");

        // In the folder of the destination, so that the move stays on one volume and is atomic.
        var partial = Path.Combine(Path.GetDirectoryName(file)!, $".{Guid.NewGuid():N}.part");
        try
        {
            var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous);
            await using (output.ConfigureAwait(false))
            {
                await CopyBodyAsync(route, output, accept, operation, cancellationToken).ConfigureAwait(false);
                await output.FlushAsync(cancellationToken).ConfigureAwait(false);
                // Reach the disk before the move, or a power cut could leave the final name on an incomplete file.
                output.Flush(flushToDisk: true);
            }
            File.Move(partial, file, overwrite);
        }
        catch
        {
            DeletePartial(partial);
            throw;
        }
    }

    private async Task<HotkeyDownloadStream> OpenAsync(HotkeyDownload download, string path, CancellationToken cancellationToken, [CallerMemberName] string operation = "")
    {
        var call = HotkeyCall.Start(operation, _logger);
        HttpResponseMessage? response = null;
        try
        {
            response = await SendAsync(call, HttpMethod.Get, path, null, null, "*/*", cancellationToken).ConfigureAwait(false);
            var stream = new HotkeyDownloadStream(download, await OpenBodyAsync(response, cancellationToken).ConfigureAwait(false), response);
            call.Succeeded(response.StatusCode);
            return stream;
        }
        catch (Exception error)
        {
            response?.Dispose();
            call.Failed(error, cancellationToken);
            throw;
        }
    }

    private async Task CopyBodyAsync(string path, Stream destination, string accept, string operation, CancellationToken cancellationToken)
    {
        var call = HotkeyCall.Start(operation, _logger);
        try
        {
            using var response = await SendAsync(call, HttpMethod.Get, path, null, null, accept, cancellationToken).ConfigureAwait(false);
            await CopyBodyAsync(response, destination, cancellationToken).ConfigureAwait(false);
            call.Succeeded(response.StatusCode);
        }
        catch (Exception error)
        {
            call.Failed(error, cancellationToken);
            throw;
        }
    }

    private static async Task CopyBodyAsync(HttpResponseMessage response, Stream destination, CancellationToken cancellationToken)
    {
        var body = await OpenBodyAsync(response, cancellationToken).ConfigureAwait(false);
        var buffer = ArrayPool<byte>.Shared.Rent(CopyBufferBytes);
        try
        {
            while (true)
            {
                int read;
                try
                {
                    read = await body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                }
                catch (IOException error)
                {
                    // Keep a lost connection apart from an error of the destination, such as a full disk.
                    throw new HttpRequestException((error as HttpIOException)?.HttpRequestError ?? HttpRequestError.Unknown,
                        "The connection was lost while the response was copied.", error);
                }
                if (read == 0)
                    return;
                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async Task<Stream> OpenBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken) =>
        new ResponseStream(await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), long.MaxValue, response.Content.Headers.ContentLength);

    private static void RollBack(Stream destination, long length, long position)
    {
        try
        {
            destination.SetLength(length);
            destination.Position = position;
        }
        catch (Exception error) when (error is IOException or NotSupportedException or ObjectDisposedException)
        {
            // The caller needs the error of the copy, not this one.
        }
    }

    private static void DeletePartial(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The caller needs the error of the copy, not this one.
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HotkeyCall call, HttpMethod method, string path, byte[]? payload, string? idempotencyKey, string accept, CancellationToken cancellationToken)
    {
        // Freeze the body: Hotkey compares the bytes when an idempotency key is replayed.
        var mayRetry = method == HttpMethod.Get || idempotencyKey is not null;
        for (var attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(method, new Uri(_baseAddress, path));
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
            catch (HttpRequestException error) when (mayRetry && attempt < _maxRetries &&
                error.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.ResponseEnded)
            {
                var pause = Backoff(TimeSpan.FromMilliseconds(250), attempt);
                call.Retrying(error, attempt + 1, _maxRetries, pause);
                await Task.Delay(pause, _time, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (response.IsSuccessStatusCode)
                return response;

            HotkeyException errorResponse;
            using (response)
                errorResponse = await ReadErrorAsync(response, cancellationToken).ConfigureAwait(false);

            var retryable = (int)errorResponse.StatusCode! is 429 or 500 or 502 or 503 or 504
                || errorResponse.Code == "idempotency_key_in_use";
            var delay = errorResponse.RetryAfter ?? Backoff(TimeSpan.FromSeconds(1), attempt);
            if (!mayRetry || attempt >= _maxRetries || !retryable || delay > _maxRetryDelay)
                throw errorResponse;
            call.Retrying(errorResponse, attempt + 1, _maxRetries, delay);
            await Task.Delay(delay, _time, cancellationToken).ConfigureAwait(false);
        }
    }

    // Doubles at each attempt, then takes a random part of 50 to 100 percent, so that clients that failed together do not come back together.
    private TimeSpan Backoff(TimeSpan first, int attempt)
    {
        var delay = first * (1 << attempt);
        return (delay < _maxRetryDelay ? delay : _maxRetryDelay) * (0.5 + Random.Shared.NextDouble() / 2);
    }

    private async Task<HotkeyException> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var retryAfter = response.Headers.RetryAfter?.Delta;
        if (response.Headers.RetryAfter?.Date is { } date)
            retryAfter = date - _time.GetUtcNow();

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

    private Task<HotkeyPage<T>> ListAsync<T>(string route, int? limit, string? after, JsonTypeInfo<HotkeyPage<T>> pageTypeInfo, CancellationToken cancellationToken, (string, string?)[]? filters = null, [CallerMemberName] string operation = "") =>
        GetAsync(Query(route, [.. filters ?? [], .. PageQuery(limit, after)]), pageTypeInfo, cancellationToken, operation);

    private static async IAsyncEnumerable<T> EnumerateAsync<T>(
        Func<string?, CancellationToken, Task<HotkeyPage<T>>> readPage, string? after, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (true)
        {
            var page = await readPage(after, cancellationToken).ConfigureAwait(false);
            foreach (var item in page.Data)
                yield return item;
            if (!page.HasMore)
                yield break;
            if (string.IsNullOrEmpty(page.NextCursor) || page.NextCursor == after)
                throw new InvalidDataException("Hotkey returned a page without an advancing cursor.");
            after = page.NextCursor;
        }
    }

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

    // Counts the bytes read from a response body, and throws once they pass the limit or if the body ends before the announced length.
    private sealed class ResponseStream(Stream inner, long limit, long? announced) : Stream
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

        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count), count);

        public override int Read(Span<byte> buffer) => Count(inner.Read(buffer), buffer.Length);

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Count(await inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).ConfigureAwait(false), count);

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Count(await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false), buffer.Length);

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

        private int Count(int read, int requested)
        {
            _total += read;
            if (read == 0 && requested > 0 && _total < announced)
                throw new HttpIOException(HttpRequestError.ResponseEnded, $"The response ended after {_total} of {announced} bytes.");
            return _total > limit ? throw ResponseTooLarge(limit) : read;
        }
    }
}
