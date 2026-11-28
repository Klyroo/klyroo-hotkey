using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;

namespace Klyroo.Hotkey;

/// <summary>Server-side client for the Hotkey HTTP API. The caller owns the supplied HTTP client.</summary>
public sealed partial class HotkeyClient
{
    public Task<HotkeyAccount> GetAccountAsync(CancellationToken cancellationToken = default) =>
        GetAsync("account", HotkeyJsonContext.Default.HotkeyAccount, cancellationToken);

    public Task<HotkeyWorkspace> GetWorkspaceAsync(CancellationToken cancellationToken = default) =>
        GetAsync("workspace", HotkeyJsonContext.Default.HotkeyWorkspace, cancellationToken);

    public Task<HotkeyWorkspace> UpdateWorkspaceAsync(WorkspaceUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return MutateAsync(HttpMethod.Patch, "workspace", settings, HotkeyJsonContext.Default.WorkspaceUpdate, HotkeyJsonContext.Default.HotkeyWorkspace, idempotencyKey, cancellationToken);
    }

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

    public async IAsyncEnumerable<HotkeyBrowser> EnumerateBrowsersAsync(BrowserFilter? filter = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        string? after = null;
        while (true)
        {
            var page = await ListBrowsersAsync(filter, 100, after, cancellationToken).ConfigureAwait(false);
            foreach (var browser in page.Data)
                yield return browser;
            if (!page.HasMore)
                yield break;
            if (string.IsNullOrEmpty(page.NextCursor) || page.NextCursor == after)
                throw new InvalidDataException("Hotkey returned a page without an advancing cursor.");
            after = page.NextCursor;
        }
    }

    public Task<HotkeyBrowser> GetBrowserAsync(string browserId, CancellationToken cancellationToken = default) =>
        GetAsync($"browsers/{Id(browserId)}", HotkeyJsonContext.Default.HotkeyBrowser, cancellationToken);

    public Task<HotkeyBrowser> CreateBrowserAsync(BrowserCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return MutateAsync(HttpMethod.Post, "browsers", settings, HotkeyJsonContext.Default.BrowserCreate, HotkeyJsonContext.Default.HotkeyBrowser, idempotencyKey, cancellationToken);
    }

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

    public Task<HotkeyBrowser> UpdateBrowserAsync(string browserId, BrowserUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return MutateAsync(HttpMethod.Patch, $"browsers/{Id(browserId)}", settings, HotkeyJsonContext.Default.BrowserUpdate, HotkeyJsonContext.Default.HotkeyBrowser, idempotencyKey, cancellationToken);
    }

    public Task<HotkeyBrowser> WakeBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateEmptyAsync(HttpMethod.Post, $"browsers/{Id(browserId)}/wake", HotkeyJsonContext.Default.HotkeyBrowser, idempotencyKey, cancellationToken);

    public Task<HotkeyBrowser> SleepBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateEmptyAsync(HttpMethod.Post, $"browsers/{Id(browserId)}/sleep", HotkeyJsonContext.Default.HotkeyBrowser, idempotencyKey, cancellationToken);

    public Task<HotkeyBrowserDeletion> DeleteBrowserAsync(string browserId, CancellationToken cancellationToken = default) =>
        ReadAsync(HttpMethod.Delete, $"browsers/{Id(browserId)}", null, null, HotkeyJsonContext.Default.HotkeyBrowserDeletion, cancellationToken);

    public Task<HotkeyPage<HotkeyTab>> ListTabsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync($"browsers/{Id(browserId)}/tabs", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyTab, cancellationToken);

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

    public Task<HotkeyPage<HotkeyAsk>> ListAsksAsync(string? browserId = null, string? status = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync("asks", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyAsk, cancellationToken, ("browser", browserId), ("status", status));

    public Task<HotkeyAsk> GetAskAsync(string askId, CancellationToken cancellationToken = default) =>
        GetAsync($"asks/{Id(askId)}", HotkeyJsonContext.Default.HotkeyAsk, cancellationToken);

    public Task<HotkeyAsk> CancelAskAsync(string askId, string? note = null, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateAsync(HttpMethod.Post, $"asks/{Id(askId)}/cancel", new CancelAskBody(note), HotkeyJsonContext.Default.CancelAskBody, HotkeyJsonContext.Default.HotkeyAsk, idempotencyKey, cancellationToken);

    public Task<HotkeyAsk> RenewAskLinkAsync(string askId, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateEmptyAsync(HttpMethod.Post, $"asks/{Id(askId)}/link", HotkeyJsonContext.Default.HotkeyAsk, idempotencyKey, cancellationToken);

    public Task<HotkeyPage<HotkeySignIn>> ListSignInsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync($"browsers/{Id(browserId)}/sign_ins", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeySignIn, cancellationToken);

    public Task ForgetSignInAsync(string browserId, string signInId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"browsers/{Id(browserId)}/sign_ins/{Id(signInId)}", cancellationToken);

    public Task<HotkeyEmbed> CreateEmbedAsync(string browserId, EmbedCreate settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Mode is not ("view" or "interact") || settings.ExpiresIn is < 30 or > 86400 || settings.Sites is { Count: > 3 })
            throw new ArgumentException("Invalid embed mode, expiration or site count.", nameof(settings));
        return ReadAsync(HttpMethod.Post, $"browsers/{Id(browserId)}/embed", Serialize(settings, HotkeyJsonContext.Default.EmbedCreate), null, HotkeyJsonContext.Default.HotkeyEmbed, cancellationToken);
    }

    public Task<HotkeyPage<HotkeyEmbed>> ListEmbedsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync($"browsers/{Id(browserId)}/embeds", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyEmbed, cancellationToken);

    public Task<HotkeyEmbed> GetEmbedAsync(string embedId, CancellationToken cancellationToken = default) =>
        GetAsync($"embeds/{Id(embedId)}", HotkeyJsonContext.Default.HotkeyEmbed, cancellationToken);

    public Task RevokeEmbedAsync(string embedId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"embeds/{Id(embedId)}", cancellationToken);

    public Task<HotkeyPage<HotkeyDownload>> ListDownloadsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync($"browsers/{Id(browserId)}/downloads", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyDownload, cancellationToken);

    public Task<HotkeyDownload> GetDownloadAsync(string downloadId, CancellationToken cancellationToken = default) =>
        GetAsync($"downloads/{Id(downloadId)}", HotkeyJsonContext.Default.HotkeyDownload, cancellationToken);

    public Task CopyDownloadToAsync(string downloadId, Stream destination, CancellationToken cancellationToken = default) =>
        CopyToAsync($"downloads/{Id(downloadId)}/content", destination, "*/*", cancellationToken);

    public Task DeleteDownloadAsync(string downloadId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"downloads/{Id(downloadId)}", cancellationToken);

    public Task<HotkeyPage<HotkeyEvent>> ListEventsAsync(string? browserId = null, string? type = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync("events", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyEvent, cancellationToken, ("browser", browserId), ("type", type));

    public Task<HotkeyUsagePage> GetUsageAsync(DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        GetAsync(Query("usage", [.. UsageQuery(from, to, browserId, externalId, groupByExternalId), .. PageQuery(limit, after)]), HotkeyJsonContext.Default.HotkeyUsagePage, cancellationToken);

    public Task CopyUsageCsvToAsync(Stream destination, DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, CancellationToken cancellationToken = default) =>
        CopyToAsync(Query("usage", UsageQuery(from, to, browserId, externalId, groupByExternalId)), destination, "text/csv", cancellationToken);

    public Task<HotkeyPage<HotkeyAgentKey>> ListAgentKeysAsync(string? browserId = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync("agent_keys", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyAgentKey, cancellationToken, ("browser", browserId));

    public Task<HotkeyAgentKey> CreateBrowserAgentKeyAsync(string browserId, string name, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return MutateAsync(HttpMethod.Post, "agent_keys", new CreateAgentKeyBody(name, Id(browserId)), HotkeyJsonContext.Default.CreateAgentKeyBody, HotkeyJsonContext.Default.HotkeyAgentKey, idempotencyKey, cancellationToken);
    }

    public Task RevokeAgentKeyAsync(string keyId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"agent_keys/{Id(keyId)}", cancellationToken);

    public Task<HotkeyWebhookEndpoint> CreateWebhookEndpointAsync(WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Url is null || settings.Events is not { Count: > 0 })
            throw new ArgumentException("An endpoint needs a URL and at least one event type.", nameof(settings));
        ValidateWebhookUrl(settings.Url);
        return MutateAsync(HttpMethod.Post, "webhook_endpoints", settings, HotkeyJsonContext.Default.WebhookEndpointSettings, HotkeyJsonContext.Default.HotkeyWebhookEndpoint, idempotencyKey, cancellationToken);
    }

    public Task<HotkeyPage<HotkeyWebhookEndpoint>> ListWebhookEndpointsAsync(int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync("webhook_endpoints", limit, after, HotkeyJsonContext.Default.HotkeyPageHotkeyWebhookEndpoint, cancellationToken);

    public Task<HotkeyWebhookEndpoint> GetWebhookEndpointAsync(string endpointId, CancellationToken cancellationToken = default) =>
        GetAsync($"webhook_endpoints/{Id(endpointId)}", HotkeyJsonContext.Default.HotkeyWebhookEndpoint, cancellationToken);

    public Task<HotkeyWebhookEndpoint> UpdateWebhookEndpointAsync(string endpointId, WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Url is { } url)
            ValidateWebhookUrl(url);
        return MutateAsync(HttpMethod.Patch, $"webhook_endpoints/{Id(endpointId)}", settings, HotkeyJsonContext.Default.WebhookEndpointSettings, HotkeyJsonContext.Default.HotkeyWebhookEndpoint, idempotencyKey, cancellationToken);
    }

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
