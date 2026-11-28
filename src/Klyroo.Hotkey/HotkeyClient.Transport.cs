using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Klyroo.Hotkey;

public sealed partial class HotkeyClient
{
    private static readonly Uri Api = new("https://console.hotkey.so/v1/");
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _http;
    private readonly AuthenticationHeaderValue _authorization;

    public HotkeyClient(HttpClient http, string apiKey)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        _http = http;
        _authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    }

    private Task<T> GetAsync<T>(string path, CancellationToken cancellationToken) =>
        ReadAsync<T>(HttpMethod.Get, path, null, null, cancellationToken);

    private Task<T> MutateAsync<T>(HttpMethod method, string path, object? body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (idempotencyKey is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        return ReadAsync<T>(method, path, body, idempotencyKey ?? Guid.NewGuid().ToString("N"), cancellationToken);
    }

    private async Task<T> ReadAsync<T>(HttpMethod method, string path, object? body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(method, path, body, idempotencyKey, "application/json", cancellationToken).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException("Hotkey returned an empty JSON result.");
    }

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

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, string? idempotencyKey, string accept, CancellationToken cancellationToken)
    {
        // Freeze the body: Hotkey compares the bytes when an idempotency key is replayed.
        var payload = body is null ? null : JsonSerializer.SerializeToUtf8Bytes(body, body.GetType(), Json);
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
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json, cancellationToken).ConfigureAwait(false);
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
        catch (JsonException)
        {
            // An intermediary can send plain text or HTML. Preserve the HTTP status and request ID.
        }
        if (retryAfter < TimeSpan.Zero)
            retryAfter = TimeSpan.Zero;
        return new HotkeyException(response.StatusCode, code, requestId, retryAfter, browser);
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private Task<HotkeyPage<T>> ListAsync<T>(string route, int? limit, string? after, CancellationToken cancellationToken, params (string, string?)[] filters) =>
        GetAsync<HotkeyPage<T>>(Query(route, [.. filters, .. PageQuery(limit, after)]), cancellationToken);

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
}
