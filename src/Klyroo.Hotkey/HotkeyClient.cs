using System.Globalization;
using System.Net;

namespace Klyroo.Hotkey;

/// <summary>Server-side client for the Hotkey HTTP API. The caller owns the supplied HTTP client.</summary>
/// <remarks>
/// <para>Every request goes to <see cref="HotkeyClientOptions.BaseAddress"/>, by default <c>https://console.hotkey.so/v1/</c>, with the API key as a bearer token.</para>
/// <para>
/// Reads (<c>GET</c>) and writes that carry an <c>Idempotency-Key</c> are retried, at most twice by default (<see cref="HotkeyClientOptions.MaxRetries"/>): after a connection error,
/// after an HTTP 429, 500, 502, 503 or 504 answer, and after the error code <c>idempotency_key_in_use</c>.
/// The client waits for the delay Hotkey asks for (<c>Retry-After</c> header or <c>retry_after</c> in the error body), or else up to 1 then 2 seconds
/// (250 then 500 milliseconds after a connection error), of which a random part is taken so that clients do not retry together.
/// If Hotkey asks for more than <see cref="HotkeyClientOptions.MaxRetryDelay"/>, by default 30 seconds, the client throws
/// <see cref="HotkeyException"/> at once with <see cref="HotkeyException.RetryAfter"/> set. Deletes and <see cref="CreateEmbedAsync"/> are sent once.
/// </para>
/// <para>
/// Resource IDs are checked before they become part of a path: they may only contain ASCII letters, digits, <c>_</c> and <c>-</c>.
/// Besides the exceptions listed on each method, a call throws <see cref="HttpRequestException"/> when the connection fails after any retries,
/// <see cref="System.Text.Json.JsonException"/> when a response is not valid JSON for the expected type,
/// and <see cref="OperationCanceledException"/> when it is cancelled.
/// </para>
/// </remarks>
public sealed partial class HotkeyClient : IHotkeyClient
{
    /// <summary>Reads the account that owns the API key, with its workspace (<c>GET /v1/account</c>).</summary>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The account.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyAccount> GetAccountAsync(CancellationToken cancellationToken = default) =>
        GetAsync("account", HotkeyJsonContext.Default.HotkeyAccount, cancellationToken);

    /// <summary>Reads the workspace settings, plan and allowed embed origins (<c>GET /v1/workspace</c>).</summary>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The workspace.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyWorkspace> GetWorkspaceAsync(CancellationToken cancellationToken = default) =>
        GetAsync("workspace", HotkeyJsonContext.Default.HotkeyWorkspace, cancellationToken);

    /// <summary>Updates the workspace settings, such as phone alerts and embed origins (<c>PATCH /v1/workspace</c>).</summary>
    /// <param name="settings">The settings to change. A null value is left out of the request.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The updated workspace.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyWorkspace> UpdateWorkspaceAsync(WorkspaceUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return MutateAsync(HttpMethod.Patch, "workspace", settings, HotkeyJsonContext.Default.WorkspaceUpdate, HotkeyJsonContext.Default.HotkeyWorkspace, idempotencyKey, cancellationToken);
    }

    /// <summary>Reads one page of browsers (<c>GET /v1/browsers</c>).</summary>
    /// <param name="filter">Sent as the <c>external_id</c>, <c>state</c>, <c>q</c> and <c>metadata[key]</c> query parameters. When null, no filter is sent.</param>
    /// <param name="limit">The page size, from 1 to 100. When null, the client does not send one.</param>
    /// <param name="after">The cursor of the previous page (<see cref="HotkeyPage{T}.NextCursor"/>), sent as <c>starting_after</c>. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>One page of browsers.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is outside 1 to 100.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyPage<HotkeyBrowser>> ListBrowsersAsync(BrowserFilter? filter = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default)
    {
        var query = new List<(string, string?)>
        {
            ("external_id", filter?.ExternalId), ("state", filter?.State), ("q", filter?.Search)
        };
        if (filter?.Metadata is { } metadata)
            query.AddRange(metadata.Select(pair => ($"metadata[{pair.Key}]", (string?)pair.Value)));
        return ListAsync("browsers", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyBrowser, cancellationToken, [.. query]);
    }

    /// <summary>Reads every browser that matches <paramref name="filter"/>, one page of 100 at a time (<c>GET /v1/browsers</c>).</summary>
    /// <param name="filter">Sent as the <c>external_id</c>, <c>state</c>, <c>q</c> and <c>metadata[key]</c> query parameters. When null, no filter is sent.</param>
    /// <param name="cancellationToken">Cancels the enumeration, the current request and any retry delay.</param>
    /// <returns>The browsers, in the order Hotkey returns them. The next page is requested when the current one is used up.</returns>
    /// <remarks>Each page request is retried like a read.</remarks>
    /// <exception cref="InvalidDataException">A page says more items follow but its cursor is missing or does not advance, or a response is the JSON literal <c>null</c> or is larger than <see cref="MaxResponseBytes"/>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public IAsyncEnumerable<HotkeyBrowser> EnumerateBrowsersAsync(BrowserFilter? filter = null, CancellationToken cancellationToken = default) =>
        EnumerateAsync((after, token) => ListBrowsersAsync(filter, 100, after, token), null, cancellationToken);

    /// <summary>Reads one browser (<c>GET /v1/browsers/{id}</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The browser.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyBrowser> GetBrowserAsync(string browserId, CancellationToken cancellationToken = default) =>
        GetAsync($"browsers/{Id(browserId)}", HotkeyJsonContext.Default.HotkeyBrowser, cancellationToken);

    /// <summary>Creates a cloud browser (<c>POST /v1/browsers</c>).</summary>
    /// <param name="settings">The name, external ID, time zone, languages and metadata of the browser.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The new browser.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes. To provision one browser per user safely, prefer <see cref="GetOrCreateBrowserAsync"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyBrowser> CreateBrowserAsync(BrowserCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return MutateAsync(HttpMethod.Post, "browsers", settings, HotkeyJsonContext.Default.BrowserCreate, HotkeyJsonContext.Default.HotkeyBrowser, idempotencyKey, cancellationToken);
    }

    /// <summary>Creates a browser for <see cref="BrowserCreate.ExternalId"/>, or returns the one that already exists for it.</summary>
    /// <param name="settings">The browser to create. <see cref="BrowserCreate.ExternalId"/> is required.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The new browser, or the existing browser with the same external ID.</returns>
    /// <remarks>Sends <c>POST /v1/browsers</c>. If Hotkey answers <c>409</c> with the code <c>browser_exists</c> and the ID of the existing browser, the client reads that browser (<c>GET /v1/browsers/{id}</c>) and checks that its external ID is the one requested.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException"><see cref="BrowserCreate.ExternalId"/> is blank, or <paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="InvalidDataException">The existing browser has a different external ID, or a response is the JSON literal <c>null</c> or is larger than <see cref="MaxResponseBytes"/>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public async Task<HotkeyBrowser> GetOrCreateBrowserAsync(BrowserCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(settings.ExternalId);
        try
        {
            return await CreateBrowserAsync(settings, idempotencyKey, cancellationToken).ConfigureAwait(false);
        }
        catch (HotkeyException error) when (error.StatusCode == HttpStatusCode.Conflict && error.Code == "browser_exists" && error.ExistingBrowserId is not null)
        {
            var existing = await GetBrowserAsync(error.ExistingBrowserId, cancellationToken).ConfigureAwait(false);
            if (existing.ExternalId != settings.ExternalId)
                throw new InvalidDataException("The existing browser no longer belongs to the requested external ID.");
            return existing;
        }
    }

    /// <summary>Updates the name, external ID, time zone, languages or metadata of a browser (<c>PATCH /v1/browsers/{id}</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="settings">The values to change. A null value is left out of the request; a null metadata value is sent as null.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The updated browser.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyBrowser> UpdateBrowserAsync(string browserId, BrowserUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return MutateAsync(HttpMethod.Patch, $"browsers/{Id(browserId)}", settings, HotkeyJsonContext.Default.BrowserUpdate, HotkeyJsonContext.Default.HotkeyBrowser, idempotencyKey, cancellationToken);
    }

    /// <summary>Wakes a sleeping browser (<c>POST /v1/browsers/{id}/wake</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The browser after the call.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyBrowser> WakeBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateEmptyAsync(HttpMethod.Post, $"browsers/{Id(browserId)}/wake", HotkeyJsonContext.Default.HotkeyBrowser, idempotencyKey, cancellationToken);

    /// <summary>Puts a browser to sleep (<c>POST /v1/browsers/{id}/sleep</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The browser after the call.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyBrowser> SleepBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateEmptyAsync(HttpMethod.Post, $"browsers/{Id(browserId)}/sleep", HotkeyJsonContext.Default.HotkeyBrowser, idempotencyKey, cancellationToken);

    /// <summary>Deletes a browser (<c>DELETE /v1/browsers/{id}</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The result of the deletion. Check <see cref="HotkeyBrowserDeletion.Deleted"/>.</returns>
    /// <remarks>Sent once: the client does not retry it.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyBrowserDeletion> DeleteBrowserAsync(string browserId, CancellationToken cancellationToken = default) =>
        ReadAsync(HttpMethod.Delete, $"browsers/{Id(browserId)}", null, null, HotkeyJsonContext.Default.HotkeyBrowserDeletion, cancellationToken);

    /// <summary>Reads one page of the tabs open in a browser (<c>GET /v1/browsers/{id}/tabs</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="limit">The page size, from 1 to 100. When null, the client does not send one.</param>
    /// <param name="after">The cursor of the previous page (<see cref="HotkeyPage{T}.NextCursor"/>), sent as <c>starting_after</c>. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>One page of tabs.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is outside 1 to 100.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyPage<HotkeyTab>> ListTabsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync($"browsers/{Id(browserId)}/tabs", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyTab, cancellationToken);

    /// <summary>Reads every tab open in a browser, one page of 100 at a time (<c>GET /v1/browsers/{id}/tabs</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="cancellationToken">Cancels the enumeration, the current request and any retry delay.</param>
    /// <returns>The tabs, in the order Hotkey returns them. The next page is requested when the current one is used up.</returns>
    /// <remarks>Each page request is retried like a read.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="InvalidDataException">A page says more items follow but its cursor is missing or does not advance, or a response is the JSON literal <c>null</c> or is larger than <see cref="MaxResponseBytes"/>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public IAsyncEnumerable<HotkeyTab> EnumerateTabsAsync(string browserId, CancellationToken cancellationToken = default)
    {
        Id(browserId);
        return EnumerateAsync((after, token) => ListTabsAsync(browserId, 100, after, token), null, cancellationToken);
    }

    /// <summary>Asks a person to take over a browser, on one open tab or at one URL (<c>POST /v1/asks</c>).</summary>
    /// <param name="settings">The browser, the reason shown to the person, and either a tab or a URL.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The new ask. Deliver <see cref="HotkeyAsk.Link"/> only to the authorized user.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException"><see cref="AskCreate.Browser"/> is not a valid ID, <see cref="AskCreate.Reason"/> is blank, the settings name both or neither of a tab and a URL, the tab is not positive, the URL is not an absolute HTTP or HTTPS address without credentials, or <paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="AskCreate.TimeoutMinutes"/> is outside 1 to 1440.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyAsk> CreateAskAsync(AskCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Id(settings.Browser);
        ArgumentException.ThrowIfNullOrWhiteSpace(settings.Reason);
        if ((settings.Tab is null) == (settings.Url is null) || settings.Tab is <= 0)
            throw new ArgumentException("Supply one existing tab or one URL.", nameof(settings));
        if (settings.Url is { } url && (!url.IsAbsoluteUri || (url.Scheme != "https" && url.Scheme != "http") || url.UserInfo.Length != 0))
            throw new ArgumentException("The URL must be an HTTP or HTTPS address without credentials.", nameof(settings));
        if (settings.TimeoutMinutes is < 1 or > 1440)
            throw new ArgumentOutOfRangeException(nameof(settings), "The ask timeout must be between 1 and 1440 minutes.");
        return MutateAsync(HttpMethod.Post, "asks", settings, HotkeyJsonContext.Default.AskCreate, HotkeyJsonContext.Default.HotkeyAsk, idempotencyKey, cancellationToken);
    }

    /// <summary>Reads one page of asks (<c>GET /v1/asks</c>).</summary>
    /// <param name="browserId">Sent as the <c>browser</c> query parameter. When null, asks of every browser are listed.</param>
    /// <param name="status">Sent as the <c>status</c> query parameter. When null, asks of every status are listed.</param>
    /// <param name="limit">The page size, from 1 to 100. When null, the client does not send one.</param>
    /// <param name="after">The cursor of the previous page (<see cref="HotkeyPage{T}.NextCursor"/>), sent as <c>starting_after</c>. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>One page of asks.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is outside 1 to 100.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyPage<HotkeyAsk>> ListAsksAsync(string? browserId = null, string? status = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync("asks", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyAsk, cancellationToken, [("browser", browserId), ("status", status)]);

    /// <summary>Reads every ask that matches, one page of 100 at a time (<c>GET /v1/asks</c>).</summary>
    /// <param name="browserId">Sent as the <c>browser</c> query parameter. When null, asks of every browser are listed.</param>
    /// <param name="status">Sent as the <c>status</c> query parameter. When null, asks of every status are listed.</param>
    /// <param name="cancellationToken">Cancels the enumeration, the current request and any retry delay.</param>
    /// <returns>The asks, in the order Hotkey returns them. The next page is requested when the current one is used up.</returns>
    /// <remarks>Each page request is retried like a read.</remarks>
    /// <exception cref="InvalidDataException">A page says more items follow but its cursor is missing or does not advance, or a response is the JSON literal <c>null</c> or is larger than <see cref="MaxResponseBytes"/>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public IAsyncEnumerable<HotkeyAsk> EnumerateAsksAsync(string? browserId = null, string? status = null, CancellationToken cancellationToken = default) =>
        EnumerateAsync((after, token) => ListAsksAsync(browserId, status, 100, after, token), null, cancellationToken);

    /// <summary>Reads one ask (<c>GET /v1/asks/{id}</c>).</summary>
    /// <param name="askId">The ID of the ask.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The ask.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentException"><paramref name="askId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyAsk> GetAskAsync(string askId, CancellationToken cancellationToken = default) =>
        GetAsync($"asks/{Id(askId)}", HotkeyJsonContext.Default.HotkeyAsk, cancellationToken);

    /// <summary>Reads an ask again and again until it ends, and returns it (<c>GET /v1/asks/{id}</c>).</summary>
    /// <param name="askId">The ID of the ask.</param>
    /// <param name="pollInterval">The time between two reads, from one second to one day. When null, 2 seconds.</param>
    /// <param name="cancellationToken">Cancels the wait. Use a <see cref="CancellationTokenSource"/> with a delay to limit it. The ask stays open: end it with <see cref="CancelAskAsync"/>.</param>
    /// <returns>The ask, once it is no longer pending. Check <see cref="HotkeyAsk.Status"/>: <c>"done"</c> means that the person finished, and the ask can also have been cancelled, have expired or have lost its tab.</returns>
    /// <remarks>
    /// For a console tool, a job or a test. A server should react to the signed webhook instead, which survives a restart: see <see cref="HotkeyWebhook"/>.
    /// Each read is retried like any read. An error that remains ends the wait, and you can call the method again.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="askId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pollInterval"/> is shorter than one second or longer than one day.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">A response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public async Task<HotkeyAsk> WaitForAskAsync(string askId, TimeSpan? pollInterval = null, CancellationToken cancellationToken = default)
    {
        var interval = pollInterval ?? TimeSpan.FromSeconds(2);
        ArgumentOutOfRangeException.ThrowIfLessThan(interval, TimeSpan.FromSeconds(1), nameof(pollInterval));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(interval, TimeSpan.FromDays(1), nameof(pollInterval));
        while (true)
        {
            var ask = await GetAskAsync(askId, cancellationToken).ConfigureAwait(false);
            // The API says "pending". "waiting" is what the examples and simulations of this package have always answered.
            if (ask.Status is not ("pending" or "waiting"))
                return ask;
            await Task.Delay(interval, _time, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Cancels an open ask (<c>POST /v1/asks/{id}/cancel</c>).</summary>
    /// <param name="askId">The ID of the ask.</param>
    /// <param name="note">An optional note sent with the cancellation.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The ask after the call.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes.</remarks>
    /// <exception cref="ArgumentException"><paramref name="askId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyAsk> CancelAskAsync(string askId, string? note = null, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateAsync(HttpMethod.Post, $"asks/{Id(askId)}/cancel", new CancelAskBody(note), HotkeyBodyJsonContext.Default.CancelAskBody, HotkeyJsonContext.Default.HotkeyAsk, idempotencyKey, cancellationToken);

    /// <summary>Issues a new handoff link for an ask (<c>POST /v1/asks/{id}/link</c>). The previous link stops working.</summary>
    /// <param name="askId">The ID of the ask.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The ask with its new <see cref="HotkeyAsk.Link"/>.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes.</remarks>
    /// <exception cref="ArgumentException"><paramref name="askId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyAsk> RenewAskLinkAsync(string askId, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateEmptyAsync(HttpMethod.Post, $"asks/{Id(askId)}/link", HotkeyJsonContext.Default.HotkeyAsk, idempotencyKey, cancellationToken);

    /// <summary>Reads one page of the sign-ins saved in a browser (<c>GET /v1/browsers/{id}/sign_ins</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="limit">The page size, from 1 to 100. When null, the client does not send one.</param>
    /// <param name="after">The cursor of the previous page (<see cref="HotkeyPage{T}.NextCursor"/>), sent as <c>starting_after</c>. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>One page of saved sign-ins.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is outside 1 to 100.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyPage<HotkeySignIn>> ListSignInsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync($"browsers/{Id(browserId)}/sign_ins", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeySignIn, cancellationToken);

    /// <summary>Reads every sign-in saved in a browser, one page of 100 at a time (<c>GET /v1/browsers/{id}/sign_ins</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="cancellationToken">Cancels the enumeration, the current request and any retry delay.</param>
    /// <returns>The saved sign-ins, in the order Hotkey returns them. The next page is requested when the current one is used up.</returns>
    /// <remarks>Each page request is retried like a read.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="InvalidDataException">A page says more items follow but its cursor is missing or does not advance, or a response is the JSON literal <c>null</c> or is larger than <see cref="MaxResponseBytes"/>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public IAsyncEnumerable<HotkeySignIn> EnumerateSignInsAsync(string browserId, CancellationToken cancellationToken = default)
    {
        Id(browserId);
        return EnumerateAsync((after, token) => ListSignInsAsync(browserId, 100, after, token), null, cancellationToken);
    }

    /// <summary>Removes a saved sign-in from a browser (<c>DELETE /v1/browsers/{id}/sign_ins/{signInId}</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="signInId">The ID of the saved sign-in.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>A task that completes when Hotkey has answered.</returns>
    /// <remarks>Sent once: the client does not retry it.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> or <paramref name="signInId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public Task ForgetSignInAsync(string browserId, string signInId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"browsers/{Id(browserId)}/sign_ins/{Id(signInId)}", cancellationToken);

    /// <summary>Creates a short-lived live view of a browser, read-only or interactive (<c>POST /v1/browsers/{id}/embed</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="settings">The mode, allowed origins and sites, and lifetime of the embed.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The new embed, with its URL and token.</returns>
    /// <remarks>Sent once, without an <c>Idempotency-Key</c>: every call mints a new token, so the client does not retry it.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException"><see cref="EmbedCreate.Mode"/> is not <c>"view"</c> or <c>"interact"</c>, <see cref="EmbedCreate.ExpiresIn"/> is outside 30 to 86400 seconds, <see cref="EmbedCreate.Sites"/> has more than 3 entries, or <paramref name="browserId"/> is not a valid ID.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyEmbed> CreateEmbedAsync(string browserId, EmbedCreate settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Mode is not ("view" or "interact") || settings.ExpiresIn is < 30 or > 86400 || settings.Sites is { Count: > 3 })
            throw new ArgumentException("Invalid embed mode, expiration or site count.", nameof(settings));
        return ReadAsync(HttpMethod.Post, $"browsers/{Id(browserId)}/embed", Serialize(settings, HotkeyJsonContext.Default.EmbedCreate), null, HotkeyJsonContext.Default.HotkeyEmbed, cancellationToken);
    }

    /// <summary>Reads one page of the embeds of a browser (<c>GET /v1/browsers/{id}/embeds</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="limit">The page size, from 1 to 100. When null, the client does not send one.</param>
    /// <param name="after">The cursor of the previous page (<see cref="HotkeyPage{T}.NextCursor"/>), sent as <c>starting_after</c>. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>One page of embeds.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is outside 1 to 100.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyPage<HotkeyEmbed>> ListEmbedsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync($"browsers/{Id(browserId)}/embeds", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyEmbed, cancellationToken);

    /// <summary>Reads every embed of a browser, one page of 100 at a time (<c>GET /v1/browsers/{id}/embeds</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="cancellationToken">Cancels the enumeration, the current request and any retry delay.</param>
    /// <returns>The embeds, in the order Hotkey returns them. The next page is requested when the current one is used up.</returns>
    /// <remarks>Each page request is retried like a read.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="InvalidDataException">A page says more items follow but its cursor is missing or does not advance, or a response is the JSON literal <c>null</c> or is larger than <see cref="MaxResponseBytes"/>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public IAsyncEnumerable<HotkeyEmbed> EnumerateEmbedsAsync(string browserId, CancellationToken cancellationToken = default)
    {
        Id(browserId);
        return EnumerateAsync((after, token) => ListEmbedsAsync(browserId, 100, after, token), null, cancellationToken);
    }

    /// <summary>Reads one embed (<c>GET /v1/embeds/{id}</c>).</summary>
    /// <param name="embedId">The ID of the embed.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The embed.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentException"><paramref name="embedId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyEmbed> GetEmbedAsync(string embedId, CancellationToken cancellationToken = default) =>
        GetAsync($"embeds/{Id(embedId)}", HotkeyJsonContext.Default.HotkeyEmbed, cancellationToken);

    /// <summary>Revokes an embed (<c>DELETE /v1/embeds/{id}</c>).</summary>
    /// <param name="embedId">The ID of the embed.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>A task that completes when Hotkey has answered.</returns>
    /// <remarks>Sent once: the client does not retry it.</remarks>
    /// <exception cref="ArgumentException"><paramref name="embedId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public Task RevokeEmbedAsync(string embedId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"embeds/{Id(embedId)}", cancellationToken);

    /// <summary>Reads one page of the files downloaded in a browser (<c>GET /v1/browsers/{id}/downloads</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="limit">The page size, from 1 to 100. When null, the client does not send one.</param>
    /// <param name="after">The cursor of the previous page (<see cref="HotkeyPage{T}.NextCursor"/>), sent as <c>starting_after</c>. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>One page of downloads.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is outside 1 to 100.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyPage<HotkeyDownload>> ListDownloadsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync($"browsers/{Id(browserId)}/downloads", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyDownload, cancellationToken);

    /// <summary>Reads every file downloaded in a browser, one page of 100 at a time (<c>GET /v1/browsers/{id}/downloads</c>).</summary>
    /// <param name="browserId">The ID of the browser.</param>
    /// <param name="cancellationToken">Cancels the enumeration, the current request and any retry delay.</param>
    /// <returns>The downloads, in the order Hotkey returns them. The next page is requested when the current one is used up.</returns>
    /// <remarks>Each page request is retried like a read.</remarks>
    /// <exception cref="ArgumentException"><paramref name="browserId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="InvalidDataException">A page says more items follow but its cursor is missing or does not advance, or a response is the JSON literal <c>null</c> or is larger than <see cref="MaxResponseBytes"/>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public IAsyncEnumerable<HotkeyDownload> EnumerateDownloadsAsync(string browserId, CancellationToken cancellationToken = default)
    {
        Id(browserId);
        return EnumerateAsync((after, token) => ListDownloadsAsync(browserId, 100, after, token), null, cancellationToken);
    }

    /// <summary>Reads the metadata of one download (<c>GET /v1/downloads/{id}</c>).</summary>
    /// <param name="downloadId">The ID of the download.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The download.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentException"><paramref name="downloadId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyDownload> GetDownloadAsync(string downloadId, CancellationToken cancellationToken = default) =>
        GetAsync($"downloads/{Id(downloadId)}", HotkeyJsonContext.Default.HotkeyDownload, cancellationToken);

    /// <summary>Copies the content of a download into <paramref name="destination"/> (<c>GET /v1/downloads/{id}/content</c>).</summary>
    /// <param name="downloadId">The ID of the download.</param>
    /// <param name="destination">A writable stream. The client does not close it.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>A task that completes when the whole file is written.</returns>
    /// <remarks>The file is streamed, not buffered, and <see cref="MaxResponseBytes"/> does not apply. The request is retried like a read until Hotkey answers. After that, a connection lost during the copy is not retried.
    /// If the copy fails or is cancelled, a <paramref name="destination"/> that can seek gets back the length and the position it had: bytes the copy overwrote are not restored. One that cannot seek can keep partial bytes.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="destination"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is not writable, or <paramref name="downloadId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public Task CopyDownloadToAsync(string downloadId, Stream destination, CancellationToken cancellationToken = default) =>
        CopyToAsync($"downloads/{Id(downloadId)}/content", destination, "*/*", cancellationToken);

    /// <summary>Saves the content of a download as a file that is complete or absent, never half written (<c>GET /v1/downloads/{id}/content</c>).</summary>
    /// <param name="downloadId">The ID of the download.</param>
    /// <param name="path">The path of the file to write. Its folder must exist. Do not build it from <see cref="HotkeyDownload.Name"/>, which comes from the site the browser visited.</param>
    /// <param name="overwrite">Whether to replace an existing file. When false, an existing file is an error.</param>
    /// <param name="cancellationToken">Cancels the request, any retry delay and the copy.</param>
    /// <returns>A task that completes when the whole file is written under its final name.</returns>
    /// <remarks>
    /// The content goes to a temporary <c>.part</c> file in the same folder, is flushed to the disk, then moved to <paramref name="path"/> in one step.
    /// If anything fails, the temporary file is deleted and an existing file keeps its content. A process that is killed can leave a <c>.part</c> file behind.
    /// The file is streamed, not buffered, and <see cref="MaxResponseBytes"/> does not apply. The request is retried like a read until Hotkey answers; a connection lost after that is not retried.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="path"/> is blank or names no file, or <paramref name="downloadId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="HttpRequestException">The connection failed after any retries, or was lost during the copy. No file is left.</exception>
    /// <exception cref="IOException">The file already exists and <paramref name="overwrite"/> is false, its folder does not exist, or it could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The process may not write to the folder or replace the file.</exception>
    public Task DownloadToFileAsync(string downloadId, string path, bool overwrite = false, CancellationToken cancellationToken = default) =>
        SaveToFileAsync($"downloads/{Id(downloadId)}/content", path, overwrite, "*/*", cancellationToken);

    /// <summary>Opens a download to read it as it arrives, with its metadata (<c>GET /v1/downloads/{id}</c>, then <c>GET /v1/downloads/{id}/content</c>).</summary>
    /// <param name="downloadId">The ID of the download.</param>
    /// <param name="cancellationToken">Cancels both requests and any retry delay. It does not cancel later reads of the stream.</param>
    /// <returns>A stream over the response, with the download in <see cref="HotkeyDownloadStream.Download"/>. Dispose it to release the connection.</returns>
    /// <remarks>Both requests are retried like a read until Hotkey answers. The content is not buffered, and <see cref="MaxResponseBytes"/> does not apply to it.</remarks>
    /// <exception cref="ArgumentException"><paramref name="downloadId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The metadata is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public async Task<HotkeyDownloadStream> OpenDownloadStreamAsync(string downloadId, CancellationToken cancellationToken = default)
    {
        var download = await GetDownloadAsync(downloadId, cancellationToken).ConfigureAwait(false);
        return await OpenAsync(download, $"downloads/{Id(downloadId)}/content", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Deletes a stored download (<c>DELETE /v1/downloads/{id}</c>).</summary>
    /// <param name="downloadId">The ID of the download.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>A task that completes when Hotkey has answered.</returns>
    /// <remarks>Sent once: the client does not retry it.</remarks>
    /// <exception cref="ArgumentException"><paramref name="downloadId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public Task DeleteDownloadAsync(string downloadId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"downloads/{Id(downloadId)}", cancellationToken);

    /// <summary>Reads one page of events (<c>GET /v1/events</c>).</summary>
    /// <param name="browserId">Sent as the <c>browser</c> query parameter. When null, events of every browser are listed.</param>
    /// <param name="type">Sent as the <c>type</c> query parameter. When null, events of every type are listed.</param>
    /// <param name="limit">The page size, from 1 to 100. When null, the client does not send one.</param>
    /// <param name="after">The cursor of the previous page (<see cref="HotkeyPage{T}.NextCursor"/>), sent as <c>starting_after</c>. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>One page of events.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is outside 1 to 100.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyPage<HotkeyEvent>> ListEventsAsync(string? browserId = null, string? type = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync("events", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyEvent, cancellationToken, [("browser", browserId), ("type", type)]);

    /// <summary>Reads every event that matches, up to the last one so far, one page of 100 at a time (<c>GET /v1/events</c>).</summary>
    /// <param name="browserId">Sent as the <c>browser</c> query parameter. When null, events of every browser are listed.</param>
    /// <param name="type">Sent as the <c>type</c> query parameter. When null, events of every type are listed.</param>
    /// <param name="after">The ID of the last event you handled (<see cref="HotkeyEvent.Id"/>), to read only those that follow. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the enumeration, the current request and any retry delay.</param>
    /// <returns>The events, in the order Hotkey returns them. The next page is requested when the current one is used up.</returns>
    /// <remarks>Each page request is retried like a read. The enumeration ends at the last event: it does not wait for the next one.</remarks>
    /// <exception cref="InvalidDataException">A page says more items follow but its cursor is missing or does not advance, or a response is the JSON literal <c>null</c> or is larger than <see cref="MaxResponseBytes"/>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public IAsyncEnumerable<HotkeyEvent> EnumerateEventsAsync(string? browserId = null, string? type = null, string? after = null, CancellationToken cancellationToken = default) =>
        EnumerateAsync((cursor, token) => ListEventsAsync(browserId, type, 100, cursor, token), after, cancellationToken);

    /// <summary>Reads one page of usage metrics (<c>GET /v1/usage</c>).</summary>
    /// <param name="from">Sent as the <c>from</c> query parameter, formatted <c>yyyy-MM-dd</c>. When null, it is not sent.</param>
    /// <param name="to">Sent as the <c>to</c> query parameter, formatted <c>yyyy-MM-dd</c>. When null, it is not sent.</param>
    /// <param name="browserId">Sent as the <c>browser</c> query parameter. When null, it is not sent.</param>
    /// <param name="externalId">Sent as the <c>external_id</c> query parameter. When null, it is not sent.</param>
    /// <param name="groupByExternalId">When true, sends <c>group_by=external_id</c>.</param>
    /// <param name="limit">The page size, from 1 to 100. When null, the client does not send one.</param>
    /// <param name="after">The cursor of the previous page (<see cref="HotkeyPage{T}.NextCursor"/>), sent as <c>starting_after</c>. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>One page of usage rows, with the totals and the period.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is outside 1 to 100.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyUsagePage> GetUsageAsync(DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        GetAsync(Query("usage", [.. UsageQuery(from, to, browserId, externalId, groupByExternalId), .. PageQuery(limit, after)]), HotkeyJsonContext.Default.HotkeyUsagePage, cancellationToken);

    /// <summary>Copies usage metrics as CSV into <paramref name="destination"/> (<c>GET /v1/usage</c> with <c>Accept: text/csv</c>).</summary>
    /// <param name="destination">A writable stream. The client does not close it.</param>
    /// <param name="from">Sent as the <c>from</c> query parameter, formatted <c>yyyy-MM-dd</c>. When null, it is not sent.</param>
    /// <param name="to">Sent as the <c>to</c> query parameter, formatted <c>yyyy-MM-dd</c>. When null, it is not sent.</param>
    /// <param name="browserId">Sent as the <c>browser</c> query parameter. When null, it is not sent.</param>
    /// <param name="externalId">Sent as the <c>external_id</c> query parameter. When null, it is not sent.</param>
    /// <param name="groupByExternalId">When true, sends <c>group_by=external_id</c>.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>A task that completes when the whole export is written.</returns>
    /// <remarks>The export is streamed, not buffered, and <see cref="MaxResponseBytes"/> does not apply. The request is retried like a read until Hotkey answers. After that, a connection lost during the copy is not retried.
    /// If the copy fails or is cancelled, a <paramref name="destination"/> that can seek gets back the length and the position it had: bytes the copy overwrote are not restored. One that cannot seek can keep partial bytes.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="destination"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is not writable.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public Task CopyUsageCsvToAsync(Stream destination, DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, CancellationToken cancellationToken = default) =>
        CopyToAsync(Query("usage", UsageQuery(from, to, browserId, externalId, groupByExternalId)), destination, "text/csv", cancellationToken);

    /// <summary>Saves usage metrics as a CSV file that is complete or absent, never half written (<c>GET /v1/usage</c> with <c>Accept: text/csv</c>).</summary>
    /// <param name="path">The path of the file to write. Its folder must exist.</param>
    /// <param name="from">Sent as the <c>from</c> query parameter, formatted <c>yyyy-MM-dd</c>. When null, it is not sent.</param>
    /// <param name="to">Sent as the <c>to</c> query parameter, formatted <c>yyyy-MM-dd</c>. When null, it is not sent.</param>
    /// <param name="browserId">Sent as the <c>browser</c> query parameter. When null, it is not sent.</param>
    /// <param name="externalId">Sent as the <c>external_id</c> query parameter. When null, it is not sent.</param>
    /// <param name="groupByExternalId">When true, sends <c>group_by=external_id</c>.</param>
    /// <param name="overwrite">Whether to replace an existing file. When false, an existing file is an error.</param>
    /// <param name="cancellationToken">Cancels the request, any retry delay and the copy.</param>
    /// <returns>A task that completes when the whole export is written under its final name.</returns>
    /// <remarks>The file is written the same way as by <see cref="DownloadToFileAsync"/>.</remarks>
    /// <exception cref="ArgumentException"><paramref name="path"/> is blank or names no file.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="HttpRequestException">The connection failed after any retries, or was lost during the copy. No file is left.</exception>
    /// <exception cref="IOException">The file already exists and <paramref name="overwrite"/> is false, its folder does not exist, or it could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The process may not write to the folder or replace the file.</exception>
    public Task ExportUsageCsvToFileAsync(string path, DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, bool overwrite = false, CancellationToken cancellationToken = default) =>
        SaveToFileAsync(Query("usage", UsageQuery(from, to, browserId, externalId, groupByExternalId)), path, overwrite, "text/csv", cancellationToken);

    /// <summary>Reads one page of agent keys (<c>GET /v1/agent_keys</c>).</summary>
    /// <param name="browserId">Sent as the <c>browser</c> query parameter. When null, keys of every browser are listed.</param>
    /// <param name="limit">The page size, from 1 to 100. When null, the client does not send one.</param>
    /// <param name="after">The cursor of the previous page (<see cref="HotkeyPage{T}.NextCursor"/>), sent as <c>starting_after</c>. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>One page of agent keys.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is outside 1 to 100.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyPage<HotkeyAgentKey>> ListAgentKeysAsync(string? browserId = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync("agent_keys", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyAgentKey, cancellationToken, [("browser", browserId)]);

    /// <summary>Reads every agent key that matches, one page of 100 at a time (<c>GET /v1/agent_keys</c>).</summary>
    /// <param name="browserId">Sent as the <c>browser</c> query parameter. When null, keys of every browser are listed.</param>
    /// <param name="cancellationToken">Cancels the enumeration, the current request and any retry delay.</param>
    /// <returns>The agent keys, in the order Hotkey returns them. The next page is requested when the current one is used up.</returns>
    /// <remarks>Each page request is retried like a read.</remarks>
    /// <exception cref="InvalidDataException">A page says more items follow but its cursor is missing or does not advance, or a response is the JSON literal <c>null</c> or is larger than <see cref="MaxResponseBytes"/>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public IAsyncEnumerable<HotkeyAgentKey> EnumerateAgentKeysAsync(string? browserId = null, CancellationToken cancellationToken = default) =>
        EnumerateAsync((after, token) => ListAgentKeysAsync(browserId, 100, after, token), null, cancellationToken);

    /// <summary>Creates an API key scoped to one browser (<c>POST /v1/agent_keys</c>).</summary>
    /// <param name="browserId">The ID of the browser the key is scoped to.</param>
    /// <param name="name">The display name of the key.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The new key. Store <see cref="HotkeyAgentKey.Secret"/> at once: it is returned on creation only.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes.</remarks>
    /// <exception cref="ArgumentException"><paramref name="name"/> is blank, <paramref name="browserId"/> is not a valid ID, or <paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyAgentKey> CreateBrowserAgentKeyAsync(string browserId, string name, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return MutateAsync(HttpMethod.Post, "agent_keys", new CreateAgentKeyBody(name, Id(browserId)), HotkeyBodyJsonContext.Default.CreateAgentKeyBody, HotkeyJsonContext.Default.HotkeyAgentKey, idempotencyKey, cancellationToken);
    }

    /// <summary>Revokes an agent key (<c>DELETE /v1/agent_keys/{id}</c>).</summary>
    /// <param name="keyId">The ID of the agent key.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>A task that completes when Hotkey has answered.</returns>
    /// <remarks>Sent once: the client does not retry it.</remarks>
    /// <exception cref="ArgumentException"><paramref name="keyId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public Task RevokeAgentKeyAsync(string keyId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"agent_keys/{Id(keyId)}", cancellationToken);

    /// <summary>Registers a webhook endpoint (<c>POST /v1/webhook_endpoints</c>).</summary>
    /// <param name="settings">The HTTPS URL, the event types to send, and an optional description.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The new endpoint. Store <see cref="HotkeyWebhookEndpoint.Secret"/> at once: it is returned on creation.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException">The settings have no URL or no event type, the URL is not an absolute HTTPS address without credentials or fragment, or <paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyWebhookEndpoint> CreateWebhookEndpointAsync(WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Url is null || settings.Events is not { Count: > 0 })
            throw new ArgumentException("An endpoint needs a URL and at least one event type.", nameof(settings));
        ValidateWebhookUrl(settings.Url);
        return MutateAsync(HttpMethod.Post, "webhook_endpoints", settings, HotkeyJsonContext.Default.WebhookEndpointSettings, HotkeyJsonContext.Default.HotkeyWebhookEndpoint, idempotencyKey, cancellationToken);
    }

    /// <summary>Reads one page of webhook endpoints (<c>GET /v1/webhook_endpoints</c>).</summary>
    /// <param name="limit">The page size, from 1 to 100. When null, the client does not send one.</param>
    /// <param name="after">The cursor of the previous page (<see cref="HotkeyPage{T}.NextCursor"/>), sent as <c>starting_after</c>. When null, the first page is read.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>One page of webhook endpoints.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is outside 1 to 100.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyPage<HotkeyWebhookEndpoint>> ListWebhookEndpointsAsync(int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync("webhook_endpoints", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyWebhookEndpoint, cancellationToken);

    /// <summary>Reads every webhook endpoint, one page of 100 at a time (<c>GET /v1/webhook_endpoints</c>).</summary>
    /// <param name="cancellationToken">Cancels the enumeration, the current request and any retry delay.</param>
    /// <returns>The webhook endpoints, in the order Hotkey returns them. The next page is requested when the current one is used up.</returns>
    /// <remarks>Each page request is retried like a read.</remarks>
    /// <exception cref="InvalidDataException">A page says more items follow but its cursor is missing or does not advance, or a response is the JSON literal <c>null</c> or is larger than <see cref="MaxResponseBytes"/>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public IAsyncEnumerable<HotkeyWebhookEndpoint> EnumerateWebhookEndpointsAsync(CancellationToken cancellationToken = default) =>
        EnumerateAsync((after, token) => ListWebhookEndpointsAsync(100, after, token), null, cancellationToken);

    /// <summary>Reads one webhook endpoint (<c>GET /v1/webhook_endpoints/{id}</c>).</summary>
    /// <param name="endpointId">The ID of the webhook endpoint.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The webhook endpoint.</returns>
    /// <remarks>Retried, up to twice by default, on a connection error or an HTTP 429, 500, 502, 503 or 504 answer.</remarks>
    /// <exception cref="ArgumentException"><paramref name="endpointId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyWebhookEndpoint> GetWebhookEndpointAsync(string endpointId, CancellationToken cancellationToken = default) =>
        GetAsync($"webhook_endpoints/{Id(endpointId)}", HotkeyJsonContext.Default.HotkeyWebhookEndpoint, cancellationToken);

    /// <summary>Updates the URL, event types or description of a webhook endpoint (<c>PATCH /v1/webhook_endpoints/{id}</c>).</summary>
    /// <param name="endpointId">The ID of the webhook endpoint.</param>
    /// <param name="settings">The values to change. A null value is left out of the request.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c> header to send. When null, the client generates one for this call. Pass your own to make your retries of the call safe.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>The updated webhook endpoint.</returns>
    /// <remarks>The request carries an <c>Idempotency-Key</c>, so it is retried like a read; the body is serialized once and every attempt sends the same bytes.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException">The URL is set but is not an absolute HTTPS address without credentials or fragment, <paramref name="endpointId"/> is not a valid ID, or <paramref name="idempotencyKey"/> is blank or is not printable ASCII.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    /// <exception cref="InvalidDataException">The response is the JSON literal <c>null</c>, or is larger than <see cref="MaxResponseBytes"/>.</exception>
    public Task<HotkeyWebhookEndpoint> UpdateWebhookEndpointAsync(string endpointId, WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Url is { } url)
            ValidateWebhookUrl(url);
        return MutateAsync(HttpMethod.Patch, $"webhook_endpoints/{Id(endpointId)}", settings, HotkeyJsonContext.Default.WebhookEndpointSettings, HotkeyJsonContext.Default.HotkeyWebhookEndpoint, idempotencyKey, cancellationToken);
    }

    /// <summary>Deletes a webhook endpoint (<c>DELETE /v1/webhook_endpoints/{id}</c>).</summary>
    /// <param name="endpointId">The ID of the webhook endpoint.</param>
    /// <param name="cancellationToken">Cancels the request and any retry delay.</param>
    /// <returns>A task that completes when Hotkey has answered.</returns>
    /// <remarks>Sent once: the client does not retry it.</remarks>
    /// <exception cref="ArgumentException"><paramref name="endpointId"/> is blank or contains a character other than an ASCII letter, a digit, <c>_</c> or <c>-</c>.</exception>
    /// <exception cref="HotkeyException">Hotkey returned an error status, after any retries.</exception>
    public Task DeleteWebhookEndpointAsync(string endpointId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"webhook_endpoints/{Id(endpointId)}", cancellationToken);

    private static void ValidateWebhookUrl(Uri url)
    {
        if (!url.IsAbsoluteUri || url.Scheme != "https" || url.UserInfo.Length != 0 || url.Fragment.Length != 0)
            throw new ArgumentException("The webhook URL must use HTTPS without credentials or a fragment.", nameof(url));
    }

    private static (string, string?)[] UsageQuery(DateOnly? from, DateOnly? to, string? browserId, string? externalId, bool groupByExternalId) =>
        [("from", from?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
         ("to", to?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
         ("browser", browserId), ("external_id", externalId), ("group_by", groupByExternalId ? "external_id" : null)];
}
