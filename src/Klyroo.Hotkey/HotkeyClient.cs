using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;

namespace Klyroo.Hotkey;

/// <summary>Server-side client for the Hotkey HTTP API. The caller owns the supplied HTTP client.</summary>
public sealed partial class HotkeyClient
{
    public Task<HotkeyAccount> GetAccountAsync(CancellationToken cancellationToken = default) =>
        GetAsync<HotkeyAccount>("account", cancellationToken);

    public Task<HotkeyWorkspace> GetWorkspaceAsync(CancellationToken cancellationToken = default) =>
        GetAsync<HotkeyWorkspace>("workspace", cancellationToken);

    public Task<HotkeyWorkspace> UpdateWorkspaceAsync(WorkspaceUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateAsync<HotkeyWorkspace>(HttpMethod.Patch, "workspace", settings, idempotencyKey, cancellationToken);

    public Task<HotkeyPage<HotkeyBrowser>> ListBrowsersAsync(BrowserFilter? filter = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default)
    {
        var query = new List<(string, string?)>
        {
            ("external_id", filter?.ExternalId), ("state", filter?.State), ("q", filter?.Search)
        };
        if (filter?.Metadata is { } metadata)
            query.AddRange(metadata.Select(pair => ($"metadata[{pair.Key}]", (string?)pair.Value)));
        return ListAsync<HotkeyBrowser>("browsers", limit, after, cancellationToken, [.. query]);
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
        GetAsync<HotkeyBrowser>($"browsers/{Id(browserId)}", cancellationToken);

    public Task<HotkeyBrowser> CreateBrowserAsync(BrowserCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateAsync<HotkeyBrowser>(HttpMethod.Post, "browsers", settings, idempotencyKey, cancellationToken);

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

    public Task<HotkeyBrowser> UpdateBrowserAsync(string browserId, BrowserUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateAsync<HotkeyBrowser>(HttpMethod.Patch, $"browsers/{Id(browserId)}", settings, idempotencyKey, cancellationToken);

    public Task<HotkeyBrowser> WakeBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateAsync<HotkeyBrowser>(HttpMethod.Post, $"browsers/{Id(browserId)}/wake", null, idempotencyKey, cancellationToken);

    public Task<HotkeyBrowser> SleepBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateAsync<HotkeyBrowser>(HttpMethod.Post, $"browsers/{Id(browserId)}/sleep", null, idempotencyKey, cancellationToken);

    public Task<HotkeyBrowserDeletion> DeleteBrowserAsync(string browserId, CancellationToken cancellationToken = default) =>
        ReadAsync<HotkeyBrowserDeletion>(HttpMethod.Delete, $"browsers/{Id(browserId)}", null, null, cancellationToken);

    public Task<HotkeyPage<HotkeyTab>> ListTabsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync<HotkeyTab>($"browsers/{Id(browserId)}/tabs", limit, after, cancellationToken);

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
        return MutateAsync<HotkeyAsk>(HttpMethod.Post, "asks", settings, idempotencyKey, cancellationToken);
    }

    public Task<HotkeyPage<HotkeyAsk>> ListAsksAsync(string? browserId = null, string? status = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync<HotkeyAsk>("asks", limit, after, cancellationToken, ("browser", browserId), ("status", status));

    public Task<HotkeyAsk> GetAskAsync(string askId, CancellationToken cancellationToken = default) =>
        GetAsync<HotkeyAsk>($"asks/{Id(askId)}", cancellationToken);

    public Task<HotkeyAsk> CancelAskAsync(string askId, string? note = null, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateAsync<HotkeyAsk>(HttpMethod.Post, $"asks/{Id(askId)}/cancel", new { note }, idempotencyKey, cancellationToken);

    public Task<HotkeyAsk> RenewAskLinkAsync(string askId, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        MutateAsync<HotkeyAsk>(HttpMethod.Post, $"asks/{Id(askId)}/link", null, idempotencyKey, cancellationToken);

    public Task<HotkeyPage<HotkeySignIn>> ListSignInsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync<HotkeySignIn>($"browsers/{Id(browserId)}/sign_ins", limit, after, cancellationToken);

    public Task ForgetSignInAsync(string browserId, string signInId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"browsers/{Id(browserId)}/sign_ins/{Id(signInId)}", cancellationToken);

    public Task<HotkeyEmbed> CreateEmbedAsync(string browserId, EmbedCreate settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Mode is not ("view" or "interact") || settings.ExpiresIn is < 30 or > 86400 || settings.Sites is { Count: > 3 })
            throw new ArgumentException("Invalid embed mode, expiration or site count.", nameof(settings));
        return ReadAsync<HotkeyEmbed>(HttpMethod.Post, $"browsers/{Id(browserId)}/embed", settings, null, cancellationToken);
    }

    public Task<HotkeyPage<HotkeyEmbed>> ListEmbedsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync<HotkeyEmbed>($"browsers/{Id(browserId)}/embeds", limit, after, cancellationToken);

    public Task<HotkeyEmbed> GetEmbedAsync(string embedId, CancellationToken cancellationToken = default) =>
        GetAsync<HotkeyEmbed>($"embeds/{Id(embedId)}", cancellationToken);

    public Task RevokeEmbedAsync(string embedId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"embeds/{Id(embedId)}", cancellationToken);

    public Task<HotkeyPage<HotkeyDownload>> ListDownloadsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync<HotkeyDownload>($"browsers/{Id(browserId)}/downloads", limit, after, cancellationToken);

    public Task<HotkeyDownload> GetDownloadAsync(string downloadId, CancellationToken cancellationToken = default) =>
        GetAsync<HotkeyDownload>($"downloads/{Id(downloadId)}", cancellationToken);

    public Task CopyDownloadToAsync(string downloadId, Stream destination, CancellationToken cancellationToken = default) =>
        CopyToAsync($"downloads/{Id(downloadId)}/content", destination, "*/*", cancellationToken);

    public Task DeleteDownloadAsync(string downloadId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"downloads/{Id(downloadId)}", cancellationToken);

    public Task<HotkeyPage<HotkeyEvent>> ListEventsAsync(string? browserId = null, string? type = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync<HotkeyEvent>("events", limit, after, cancellationToken, ("browser", browserId), ("type", type));

    public Task<HotkeyUsagePage> GetUsageAsync(DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        GetAsync<HotkeyUsagePage>(Query("usage", [.. UsageQuery(from, to, browserId, externalId, groupByExternalId), .. PageQuery(limit, after)]), cancellationToken);

    public Task CopyUsageCsvToAsync(Stream destination, DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, CancellationToken cancellationToken = default) =>
        CopyToAsync(Query("usage", UsageQuery(from, to, browserId, externalId, groupByExternalId)), destination, "text/csv", cancellationToken);

    public Task<HotkeyPage<HotkeyAgentKey>> ListAgentKeysAsync(string? browserId = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync<HotkeyAgentKey>("agent_keys", limit, after, cancellationToken, ("browser", browserId));

    public Task<HotkeyAgentKey> CreateBrowserAgentKeyAsync(string browserId, string name, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return MutateAsync<HotkeyAgentKey>(HttpMethod.Post, "agent_keys", new { name, browser = Id(browserId) }, idempotencyKey, cancellationToken);
    }

    public Task RevokeAgentKeyAsync(string keyId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"agent_keys/{Id(keyId)}", cancellationToken);

    public Task<HotkeyWebhookEndpoint> CreateWebhookEndpointAsync(WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Url is null || settings.Events is not { Count: > 0 })
            throw new ArgumentException("An endpoint needs a URL and at least one event type.", nameof(settings));
        ValidateWebhookUrl(settings.Url);
        return MutateAsync<HotkeyWebhookEndpoint>(HttpMethod.Post, "webhook_endpoints", settings, idempotencyKey, cancellationToken);
    }

    public Task<HotkeyPage<HotkeyWebhookEndpoint>> ListWebhookEndpointsAsync(int? limit = null, string? after = null, CancellationToken cancellationToken = default) =>
        ListAsync<HotkeyWebhookEndpoint>("webhook_endpoints", limit, after, cancellationToken);

    public Task<HotkeyWebhookEndpoint> GetWebhookEndpointAsync(string endpointId, CancellationToken cancellationToken = default) =>
        GetAsync<HotkeyWebhookEndpoint>($"webhook_endpoints/{Id(endpointId)}", cancellationToken);

    public Task<HotkeyWebhookEndpoint> UpdateWebhookEndpointAsync(string endpointId, WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Url is { } url)
            ValidateWebhookUrl(url);
        return MutateAsync<HotkeyWebhookEndpoint>(HttpMethod.Patch, $"webhook_endpoints/{Id(endpointId)}", settings, idempotencyKey, cancellationToken);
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
