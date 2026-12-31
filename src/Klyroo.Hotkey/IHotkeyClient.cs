namespace Klyroo.Hotkey;

/// <summary>The operations of <see cref="HotkeyClient"/>, to depend on in your services and to replace in their tests.</summary>
/// <remarks>
/// <see cref="HotkeyServiceCollectionExtensions.AddKlyrooHotkey(Microsoft.Extensions.DependencyInjection.IServiceCollection, Func{IServiceProvider, string})"/>
/// registers it. Each new operation of the Hotkey API adds a member, in a minor version too: build your test doubles with a mocking library,
/// or give a real <see cref="HotkeyClient"/> an <see cref="HttpMessageHandler"/> of your own.
/// </remarks>
public interface IHotkeyClient
{
    /// <inheritdoc cref="HotkeyClient.GetAccountAsync" />
    Task<HotkeyAccount> GetAccountAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.GetWorkspaceAsync" />
    Task<HotkeyWorkspace> GetWorkspaceAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.UpdateWorkspaceAsync" />
    Task<HotkeyWorkspace> UpdateWorkspaceAsync(WorkspaceUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ListBrowsersAsync" />
    Task<HotkeyPage<HotkeyBrowser>> ListBrowsersAsync(BrowserFilter? filter = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.EnumerateBrowsersAsync" />
    IAsyncEnumerable<HotkeyBrowser> EnumerateBrowsersAsync(BrowserFilter? filter = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.GetBrowserAsync" />
    Task<HotkeyBrowser> GetBrowserAsync(string browserId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.CreateBrowserAsync" />
    Task<HotkeyBrowser> CreateBrowserAsync(BrowserCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.GetOrCreateBrowserAsync" />
    Task<HotkeyBrowser> GetOrCreateBrowserAsync(BrowserCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.UpdateBrowserAsync" />
    Task<HotkeyBrowser> UpdateBrowserAsync(string browserId, BrowserUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.WakeBrowserAsync" />
    Task<HotkeyBrowser> WakeBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.SleepBrowserAsync" />
    Task<HotkeyBrowser> SleepBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.DeleteBrowserAsync" />
    Task<HotkeyBrowserDeletion> DeleteBrowserAsync(string browserId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ListTabsAsync" />
    Task<HotkeyPage<HotkeyTab>> ListTabsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.EnumerateTabsAsync" />
    IAsyncEnumerable<HotkeyTab> EnumerateTabsAsync(string browserId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.CreateAskAsync" />
    Task<HotkeyAsk> CreateAskAsync(AskCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ListAsksAsync" />
    Task<HotkeyPage<HotkeyAsk>> ListAsksAsync(string? browserId = null, string? status = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.EnumerateAsksAsync" />
    IAsyncEnumerable<HotkeyAsk> EnumerateAsksAsync(string? browserId = null, string? status = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.GetAskAsync" />
    Task<HotkeyAsk> GetAskAsync(string askId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.WaitForAskAsync" />
    Task<HotkeyAsk> WaitForAskAsync(string askId, TimeSpan? pollInterval = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.CancelAskAsync" />
    Task<HotkeyAsk> CancelAskAsync(string askId, string? note = null, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.RenewAskLinkAsync" />
    Task<HotkeyAsk> RenewAskLinkAsync(string askId, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ListSignInsAsync" />
    Task<HotkeyPage<HotkeySignIn>> ListSignInsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.EnumerateSignInsAsync" />
    IAsyncEnumerable<HotkeySignIn> EnumerateSignInsAsync(string browserId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ForgetSignInAsync" />
    Task ForgetSignInAsync(string browserId, string signInId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.CreateEmbedAsync" />
    Task<HotkeyEmbed> CreateEmbedAsync(string browserId, EmbedCreate settings, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ListEmbedsAsync" />
    Task<HotkeyPage<HotkeyEmbed>> ListEmbedsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.EnumerateEmbedsAsync" />
    IAsyncEnumerable<HotkeyEmbed> EnumerateEmbedsAsync(string browserId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.GetEmbedAsync" />
    Task<HotkeyEmbed> GetEmbedAsync(string embedId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.RevokeEmbedAsync" />
    Task RevokeEmbedAsync(string embedId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ListDownloadsAsync" />
    Task<HotkeyPage<HotkeyDownload>> ListDownloadsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.EnumerateDownloadsAsync" />
    IAsyncEnumerable<HotkeyDownload> EnumerateDownloadsAsync(string browserId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.GetDownloadAsync" />
    Task<HotkeyDownload> GetDownloadAsync(string downloadId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.CopyDownloadToAsync" />
    Task CopyDownloadToAsync(string downloadId, Stream destination, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.DownloadToFileAsync" />
    Task DownloadToFileAsync(string downloadId, string path, bool overwrite = false, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.OpenDownloadStreamAsync" />
    Task<HotkeyDownloadStream> OpenDownloadStreamAsync(string downloadId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.DeleteDownloadAsync" />
    Task DeleteDownloadAsync(string downloadId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ListEventsAsync" />
    Task<HotkeyPage<HotkeyEvent>> ListEventsAsync(string? browserId = null, string? type = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.EnumerateEventsAsync" />
    IAsyncEnumerable<HotkeyEvent> EnumerateEventsAsync(string? browserId = null, string? type = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.GetUsageAsync" />
    Task<HotkeyUsagePage> GetUsageAsync(DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, int? limit = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.CopyUsageCsvToAsync" />
    Task CopyUsageCsvToAsync(Stream destination, DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ExportUsageCsvToFileAsync" />
    Task ExportUsageCsvToFileAsync(string path, DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, bool overwrite = false, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ListAgentKeysAsync" />
    Task<HotkeyPage<HotkeyAgentKey>> ListAgentKeysAsync(string? browserId = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.EnumerateAgentKeysAsync" />
    IAsyncEnumerable<HotkeyAgentKey> EnumerateAgentKeysAsync(string? browserId = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.CreateBrowserAgentKeyAsync" />
    Task<HotkeyAgentKey> CreateBrowserAgentKeyAsync(string browserId, string name, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.RevokeAgentKeyAsync" />
    Task RevokeAgentKeyAsync(string keyId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.CreateWebhookEndpointAsync" />
    Task<HotkeyWebhookEndpoint> CreateWebhookEndpointAsync(WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.ListWebhookEndpointsAsync" />
    Task<HotkeyPage<HotkeyWebhookEndpoint>> ListWebhookEndpointsAsync(int? limit = null, string? after = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.EnumerateWebhookEndpointsAsync" />
    IAsyncEnumerable<HotkeyWebhookEndpoint> EnumerateWebhookEndpointsAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.GetWebhookEndpointAsync" />
    Task<HotkeyWebhookEndpoint> GetWebhookEndpointAsync(string endpointId, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.UpdateWebhookEndpointAsync" />
    Task<HotkeyWebhookEndpoint> UpdateWebhookEndpointAsync(string endpointId, WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="HotkeyClient.DeleteWebhookEndpointAsync" />
    Task DeleteWebhookEndpointAsync(string endpointId, CancellationToken cancellationToken = default);
}
