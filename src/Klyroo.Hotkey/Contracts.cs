using System.Text.Json;

namespace Klyroo.Hotkey;

public sealed record HotkeyPage<T>(IReadOnlyList<T> Data, bool HasMore, string? NextCursor);
public sealed record HotkeyAccount(string Id, string Name, bool Waiting, HotkeyWorkspace Workspace, string? Browser);
public sealed record HotkeyWorkspace(string Id, string Name, bool Personal, string Role, bool PhoneAlerts, IReadOnlyList<string>? EmbedOrigins, JsonElement Plan);
public sealed record WorkspaceUpdate(bool? PhoneAlerts = null, IReadOnlyList<string>? EmbedOrigins = null);

public sealed record HotkeyBrowser(
    string Id, string Name, string? ExternalId, string State, string Agent, int WaitingAsks,
    string? TimeZone, IReadOnlyList<string>? Languages, IReadOnlyDictionary<string, string>? Metadata);

public sealed record BrowserCreate(
    string? Name = null, string? ExternalId = null, string? TimeZone = null,
    IReadOnlyList<string>? Languages = null, IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record BrowserUpdate(
    string? Name = null, string? ExternalId = null, string? TimeZone = null,
    IReadOnlyList<string>? Languages = null, IReadOnlyDictionary<string, string?>? Metadata = null);

public sealed record BrowserFilter(
    string? ExternalId = null, string? State = null, string? Search = null, IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record HotkeyBrowserRef(string Id, string? Name, string? ExternalId);
public sealed record HotkeyBrowserDeletion(string Id, string? ExternalId, bool Deleted, string Status);
public sealed record HotkeyTab(int Id, string Title, Uri? Url, string State);

public sealed record AskCreate(
    string Browser, string Reason, int? Tab = null, Uri? Url = null, int? TimeoutMinutes = null,
    Uri? ReturnUrl = null, bool SaveSignIn = false);

// One-time links and credentials are deliberately kept out of generated record ToString output.
public sealed class HotkeyAsk
{
    public required string Id { get; init; }
    public required HotkeyBrowserRef Browser { get; init; }
    public required string Status { get; init; }
    public string? Reason { get; init; }
    public int Tab { get; init; }
    public DateTimeOffset? Expires { get; init; }
    public Uri? Link { get; init; }
    public DateTimeOffset? LinkExpires { get; init; }
    public string? Note { get; init; }
    public bool SaveSignIn { get; init; }
}

public sealed record EmbedCreate(
    IReadOnlyList<string>? Origins = null, IReadOnlyList<string>? Sites = null, int? ExpiresIn = null, string Mode = "view");

public sealed class HotkeyEmbed
{
    public required string Id { get; init; }
    public required string Browser { get; init; }
    public required string Status { get; init; }
    public string? Mode { get; init; }
    public IReadOnlyList<string>? Origins { get; init; }
    public IReadOnlyList<string>? Sites { get; init; }
    public DateTimeOffset? Expires { get; init; }
    public string? EndedWhy { get; init; }
    public Uri? Url { get; init; }
    public string? Token { get; init; }
}

public sealed record HotkeyDownload(string Id, string Name, string? MediaType, long? SizeBytes, string State, DateTimeOffset? Expires);
public sealed record HotkeyEvent(string Id, string Type, DateTimeOffset Created, HotkeyBrowserRef? Browser, JsonElement Data);
public sealed record HotkeySignIn(string Id, string Site, string? Username, string? SavedBy, DateTimeOffset? LastUsed);
public sealed record HotkeyUsagePage(
    IReadOnlyList<HotkeyUsage> Data, bool HasMore, string? NextCursor, JsonElement Total, DateTimeOffset From, DateTimeOffset To);
public sealed record HotkeyUsage(
    string? Id, string? ExternalId, HotkeyBrowserRef? Browser, long AwakeMinutes, long AgentCalls, long Asks,
    long Downloads, long DownloadBytes, long? StorageBytes);

public sealed class HotkeyAgentKey
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Browser { get; init; }
    public DateTimeOffset? Expires { get; init; }
    public string? Secret { get; init; }
}

public sealed record WebhookEndpointSettings(Uri? Url = null, IReadOnlyList<string>? Events = null, string? Description = null);

public sealed class HotkeyWebhookEndpoint
{
    public required string Id { get; init; }
    public required Uri Url { get; init; }
    public required IReadOnlyList<string> Events { get; init; }
    public string? Description { get; init; }
    public JsonElement LastDelivery { get; init; }
    public string? Secret { get; init; }
}
