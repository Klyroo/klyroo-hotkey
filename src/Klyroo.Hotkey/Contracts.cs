using System.Text.Json;

namespace Klyroo.Hotkey;

/// <summary>One page of a cursor-paginated list.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <param name="Data">The items of this page.</param>
/// <param name="HasMore">Whether more items follow this page.</param>
/// <param name="NextCursor">The cursor to pass as <c>after</c> to read the next page, or null.</param>
public sealed record HotkeyPage<T>(IReadOnlyList<T> Data, bool HasMore, string? NextCursor);

/// <summary>The account that owns the API key, returned by <see cref="HotkeyClient.GetAccountAsync"/>.</summary>
/// <param name="Id">The account ID.</param>
/// <param name="Name">The account name.</param>
/// <param name="Waiting">The <c>waiting</c> flag Hotkey returns for the account.</param>
/// <param name="Workspace">The workspace of the account.</param>
/// <param name="Browser">The <c>browser</c> value Hotkey returns for the account, or null.</param>
public sealed record HotkeyAccount(string Id, string Name, bool Waiting, HotkeyWorkspace Workspace, string? Browser);

/// <summary>A Hotkey workspace and its settings.</summary>
/// <param name="Id">The workspace ID.</param>
/// <param name="Name">The workspace name.</param>
/// <param name="Personal">Whether it is a personal workspace.</param>
/// <param name="Role">The <c>role</c> value Hotkey returns for the workspace.</param>
/// <param name="PhoneAlerts">Whether phone alerts are on.</param>
/// <param name="EmbedOrigins">The origins allowed to embed a live view, or null.</param>
/// <param name="Plan">The plan, as the raw JSON Hotkey returns.</param>
public sealed record HotkeyWorkspace(string Id, string Name, bool Personal, string Role, bool PhoneAlerts, IReadOnlyList<string>? EmbedOrigins, JsonElement Plan);

/// <summary>The workspace settings to change with <see cref="HotkeyClient.UpdateWorkspaceAsync"/>. A null value is left out of the request.</summary>
/// <param name="PhoneAlerts">Turns phone alerts on or off.</param>
/// <param name="EmbedOrigins">The origins allowed to embed a live view, such as <c>https://app.example.com</c>.</param>
public sealed record WorkspaceUpdate(bool? PhoneAlerts = null, IReadOnlyList<string>? EmbedOrigins = null);

/// <summary>A persistent cloud browser.</summary>
/// <param name="Id">The browser ID.</param>
/// <param name="Name">The browser name.</param>
/// <param name="ExternalId">Your own identifier for the browser, such as a user ID, or null.</param>
/// <param name="State">The state of the browser, such as <c>"awake"</c>.</param>
/// <param name="Agent">The <c>agent</c> value Hotkey returns for the browser.</param>
/// <param name="WaitingAsks">The number of asks waiting for a person.</param>
/// <param name="TimeZone">The time zone of the browser, such as <c>"Europe/Paris"</c>, or null.</param>
/// <param name="Languages">The languages of the browser, such as <c>"fr-FR"</c>, or null.</param>
/// <param name="Metadata">Your own key-value pairs, or null.</param>
public sealed record HotkeyBrowser(
    string Id, string Name, string? ExternalId, string State, string Agent, int WaitingAsks,
    string? TimeZone, IReadOnlyList<string>? Languages, IReadOnlyDictionary<string, string>? Metadata);

/// <summary>The browser to create with <see cref="HotkeyClient.CreateBrowserAsync"/> or <see cref="HotkeyClient.GetOrCreateBrowserAsync"/>. A null value is left out of the request.</summary>
/// <param name="Name">The browser name.</param>
/// <param name="ExternalId">Your own identifier for the browser, such as a user ID. Required by <see cref="HotkeyClient.GetOrCreateBrowserAsync"/>.</param>
/// <param name="TimeZone">The time zone of the browser, such as <c>"Europe/Paris"</c>.</param>
/// <param name="Languages">The languages of the browser, such as <c>"fr-FR"</c>.</param>
/// <param name="Metadata">Your own key-value pairs.</param>
public sealed record BrowserCreate(
    string? Name = null, string? ExternalId = null, string? TimeZone = null,
    IReadOnlyList<string>? Languages = null, IReadOnlyDictionary<string, string>? Metadata = null);

/// <summary>The browser values to change with <see cref="HotkeyClient.UpdateBrowserAsync"/>. A null value is left out of the request.</summary>
/// <param name="Name">The new name.</param>
/// <param name="ExternalId">The new external ID.</param>
/// <param name="TimeZone">The new time zone, such as <c>"America/New_York"</c>.</param>
/// <param name="Languages">The new languages, such as <c>"en-US"</c>.</param>
/// <param name="Metadata">The metadata keys to change. A key with a null value is sent as null, to clear that key.</param>
public sealed record BrowserUpdate(
    string? Name = null, string? ExternalId = null, string? TimeZone = null,
    IReadOnlyList<string>? Languages = null, IReadOnlyDictionary<string, string?>? Metadata = null);

/// <summary>The filter of <see cref="HotkeyClient.ListBrowsersAsync"/> and <see cref="HotkeyClient.EnumerateBrowsersAsync"/>. A null value is not sent.</summary>
/// <param name="ExternalId">Sent as the <c>external_id</c> query parameter.</param>
/// <param name="State">Sent as the <c>state</c> query parameter, such as <c>"awake"</c>.</param>
/// <param name="Search">Sent as the <c>q</c> query parameter.</param>
/// <param name="Metadata">Each pair is sent as a <c>metadata[key]=value</c> query parameter.</param>
public sealed record BrowserFilter(
    string? ExternalId = null, string? State = null, string? Search = null, IReadOnlyDictionary<string, string>? Metadata = null);

/// <summary>A short reference to a browser, inside an ask, an event or a usage row.</summary>
/// <param name="Id">The browser ID.</param>
/// <param name="Name">The browser name, or null.</param>
/// <param name="ExternalId">Your own identifier for the browser, or null.</param>
public sealed record HotkeyBrowserRef(string Id, string? Name, string? ExternalId);

/// <summary>The result of <see cref="HotkeyClient.DeleteBrowserAsync"/>.</summary>
/// <param name="Id">The browser ID.</param>
/// <param name="ExternalId">Your own identifier for the browser, or null.</param>
/// <param name="Deleted">Whether the browser was deleted.</param>
/// <param name="Status">The <c>status</c> value Hotkey returns for the deletion.</param>
public sealed record HotkeyBrowserDeletion(string Id, string? ExternalId, bool Deleted, string Status);

/// <summary>A tab open in a browser.</summary>
/// <param name="Id">The tab number, to pass as <see cref="AskCreate.Tab"/>.</param>
/// <param name="Title">The page title.</param>
/// <param name="Url">The page address, or null.</param>
/// <param name="State">The state of the tab.</param>
public sealed record HotkeyTab(int Id, string Title, Uri? Url, string State);

/// <summary>The ask to create with <see cref="HotkeyClient.CreateAskAsync"/>. Set either <c>Tab</c> or <c>Url</c>, not both.</summary>
/// <param name="Browser">The ID of the browser the person takes over.</param>
/// <param name="Reason">What the person is asked to do. Must not be blank.</param>
/// <param name="Tab">A positive number of an open tab.</param>
/// <param name="Url">An absolute HTTP or HTTPS address without credentials, to open for the person.</param>
/// <param name="TimeoutMinutes">How long the ask stays open, from 1 to 1440 minutes. When null, it is not sent.</param>
/// <param name="ReturnUrl">The address sent as <c>return_url</c>, or null.</param>
/// <param name="SaveSignIn">Whether to offer the person to save their sign-in.</param>
public sealed record AskCreate(
    string Browser, string Reason, int? Tab = null, Uri? Url = null, int? TimeoutMinutes = null,
    Uri? ReturnUrl = null, bool SaveSignIn = false);

/// <summary>A request for a person to take over a browser (a human handoff).</summary>
/// <remarks>A class rather than a record, so that its generated <c>ToString()</c> does not print the one-time link.</remarks>
public sealed class HotkeyAsk
{
    /// <summary>Gets the ask ID.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the browser the person takes over.</summary>
    public required HotkeyBrowserRef Browser { get; init; }

    /// <summary>Gets the state of the ask, such as <c>"pending"</c>, <c>"done"</c>, <c>"cancelled"</c> or <c>"expired"</c>.</summary>
    public required string Status { get; init; }

    /// <summary>Gets what the person is asked to do, or null.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets the number of the tab the ask targets.</summary>
    public int Tab { get; init; }

    /// <summary>Gets when the ask times out, or null.</summary>
    public DateTimeOffset? Expires { get; init; }

    /// <summary>Gets the expiring handoff link, or null. Deliver it only to the authorized user, and do not log it.</summary>
    public Uri? Link { get; init; }

    /// <summary>Gets when <see cref="Link"/> expires, or null.</summary>
    public DateTimeOffset? LinkExpires { get; init; }

    /// <summary>Gets the note sent when the ask was resolved or cancelled, or null.</summary>
    public string? Note { get; init; }

    /// <summary>Gets whether the person is offered to save their sign-in.</summary>
    public bool SaveSignIn { get; init; }
}

/// <summary>The live view to create with <see cref="HotkeyClient.CreateEmbedAsync"/>.</summary>
/// <param name="Origins">The origins allowed to embed it, or null.</param>
/// <param name="Sites">The sites it is restricted to, at most 3, or null.</param>
/// <param name="ExpiresIn">Its lifetime, from 30 to 86400 seconds. When null, it is not sent.</param>
/// <param name="Mode"><c>"view"</c> for a read-only view, or <c>"interact"</c> to let the person use the browser.</param>
public sealed record EmbedCreate(
    IReadOnlyList<string>? Origins = null, IReadOnlyList<string>? Sites = null, int? ExpiresIn = null, string Mode = "view");

/// <summary>A short-lived live view of a browser.</summary>
/// <remarks>A class rather than a record, so that its generated <c>ToString()</c> does not print the URL and the token.</remarks>
public sealed class HotkeyEmbed
{
    /// <summary>Gets the embed ID.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the ID of the browser it shows.</summary>
    public required string Browser { get; init; }

    /// <summary>Gets the state of the embed.</summary>
    public required string Status { get; init; }

    /// <summary>Gets <c>"view"</c> or <c>"interact"</c>, or null.</summary>
    public string? Mode { get; init; }

    /// <summary>Gets the origins allowed to embed it, or null.</summary>
    public IReadOnlyList<string>? Origins { get; init; }

    /// <summary>Gets the sites it is restricted to, or null.</summary>
    public IReadOnlyList<string>? Sites { get; init; }

    /// <summary>Gets when it expires, or null.</summary>
    public DateTimeOffset? Expires { get; init; }

    /// <summary>Gets why it ended, or null while it is active.</summary>
    public string? EndedWhy { get; init; }

    /// <summary>Gets the short-lived embed URL, or null. Deliver it only to the authorized user.</summary>
    public Uri? Url { get; init; }

    /// <summary>Gets the embed token, or null. It is returned on creation.</summary>
    public string? Token { get; init; }
}

/// <summary>A file downloaded in a browser.</summary>
/// <param name="Id">The download ID.</param>
/// <param name="Name">The file name.</param>
/// <param name="MediaType">The media type, or null.</param>
/// <param name="SizeBytes">The size in bytes, or null.</param>
/// <param name="State">The state of the download.</param>
/// <param name="Expires">When the stored file expires, or null.</param>
public sealed record HotkeyDownload(string Id, string Name, string? MediaType, long? SizeBytes, string State, DateTimeOffset? Expires);

/// <summary>An event, from a verified webhook delivery or from <see cref="HotkeyClient.ListEventsAsync"/>.</summary>
/// <param name="Id">The event ID. Use it to deduplicate deliveries.</param>
/// <param name="Type">The event type, such as <c>"ask.done"</c>.</param>
/// <param name="Created">When the event was created.</param>
/// <param name="Browser">The browser the event is about, or null.</param>
/// <param name="Data">The event payload, as the raw JSON Hotkey sent.</param>
public sealed record HotkeyEvent(string Id, string Type, DateTimeOffset Created, HotkeyBrowserRef? Browser, JsonElement Data);

/// <summary>A sign-in saved in a browser. It holds no password.</summary>
/// <param name="Id">The saved sign-in ID.</param>
/// <param name="Site">The site it signs in to.</param>
/// <param name="Username">The user name, or null.</param>
/// <param name="SavedBy">The <c>saved_by</c> value Hotkey returns, or null.</param>
/// <param name="LastUsed">When it was last used, or null.</param>
public sealed record HotkeySignIn(string Id, string Site, string? Username, string? SavedBy, DateTimeOffset? LastUsed);

/// <summary>One page of usage metrics, returned by <see cref="HotkeyClient.GetUsageAsync"/>.</summary>
/// <param name="Data">The usage rows of this page.</param>
/// <param name="HasMore">Whether more rows follow this page.</param>
/// <param name="NextCursor">The cursor to pass as <c>after</c> to read the next page, or null.</param>
/// <param name="Total">The totals, as the raw JSON Hotkey returns.</param>
/// <param name="From">The start of the period.</param>
/// <param name="To">The end of the period.</param>
public sealed record HotkeyUsagePage(
    IReadOnlyList<HotkeyUsage> Data, bool HasMore, string? NextCursor, JsonElement Total, DateTimeOffset From, DateTimeOffset To);

/// <summary>The usage of one browser, or of one external ID when grouped by external ID.</summary>
/// <param name="Id">The row ID, or null.</param>
/// <param name="ExternalId">The external ID, or null.</param>
/// <param name="Browser">The browser, or null.</param>
/// <param name="AwakeMinutes">The minutes the browser was awake.</param>
/// <param name="AgentCalls">The number of agent calls.</param>
/// <param name="Asks">The number of asks.</param>
/// <param name="Downloads">The number of downloads.</param>
/// <param name="DownloadBytes">The bytes downloaded.</param>
/// <param name="StorageBytes">The bytes stored, or null.</param>
public sealed record HotkeyUsage(
    string? Id, string? ExternalId, HotkeyBrowserRef? Browser, long AwakeMinutes, long AgentCalls, long Asks,
    long Downloads, long DownloadBytes, long? StorageBytes);

/// <summary>A Hotkey API key, such as one scoped to a single browser.</summary>
/// <remarks>A class rather than a record, so that its generated <c>ToString()</c> does not print the secret.</remarks>
public sealed class HotkeyAgentKey
{
    /// <summary>Gets the key ID.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the display name of the key.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the ID of the browser the key is scoped to, or null for a workspace key.</summary>
    public string? Browser { get; init; }

    /// <summary>Gets when the key expires, or null.</summary>
    public DateTimeOffset? Expires { get; init; }

    /// <summary>Gets the secret value of the key, returned on creation only. Never log it.</summary>
    public string? Secret { get; init; }
}

/// <summary>The webhook endpoint to create or change. A null value is left out of the request.</summary>
/// <param name="Url">The HTTPS address that receives deliveries, without credentials or fragment. Required to create an endpoint.</param>
/// <param name="Events">The event types to send, such as <c>"ask.done"</c>. At least one is required to create an endpoint.</param>
/// <param name="Description">A description of the endpoint.</param>
public sealed record WebhookEndpointSettings(Uri? Url = null, IReadOnlyList<string>? Events = null, string? Description = null);

/// <summary>A registered webhook endpoint.</summary>
/// <remarks>A class rather than a record, so that its generated <c>ToString()</c> does not print the signing secret.</remarks>
public sealed class HotkeyWebhookEndpoint
{
    /// <summary>Gets the endpoint ID.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the HTTPS address that receives deliveries.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the event types sent to the endpoint.</summary>
    public required IReadOnlyList<string> Events { get; init; }

    /// <summary>Gets the description, or null.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the latest delivery attempt, as the raw JSON Hotkey returns.</summary>
    public JsonElement LastDelivery { get; init; }

    /// <summary>Gets the signing secret to pass to <see cref="HotkeyWebhook.VerifyAndRead(ReadOnlySpan{byte}, string, string, Nullable{DateTimeOffset})"/>, or null. It is returned on creation.</summary>
    public string? Secret { get; init; }
}
