using System.Text.Json;
using System.Text.Json.Serialization;

namespace Klyroo.Hotkey;

internal sealed record CancelAskBody(string? Note);
internal sealed record CreateAgentKeyBody(string Name, string Browser);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(HotkeyAccount))]
[JsonSerializable(typeof(HotkeyWorkspace))]
[JsonSerializable(typeof(WorkspaceUpdate))]
[JsonSerializable(typeof(HotkeyBrowser))]
[JsonSerializable(typeof(HotkeyPage<HotkeyBrowser>))]
[JsonSerializable(typeof(BrowserCreate))]
[JsonSerializable(typeof(BrowserUpdate))]
[JsonSerializable(typeof(HotkeyBrowserRef))]
[JsonSerializable(typeof(HotkeyBrowserDeletion))]
[JsonSerializable(typeof(HotkeyTab))]
[JsonSerializable(typeof(HotkeyPage<HotkeyTab>))]
[JsonSerializable(typeof(AskCreate))]
[JsonSerializable(typeof(HotkeyAsk))]
[JsonSerializable(typeof(HotkeyPage<HotkeyAsk>))]
[JsonSerializable(typeof(CancelAskBody))]
[JsonSerializable(typeof(HotkeySignIn))]
[JsonSerializable(typeof(HotkeyPage<HotkeySignIn>))]
[JsonSerializable(typeof(EmbedCreate))]
[JsonSerializable(typeof(HotkeyEmbed))]
[JsonSerializable(typeof(HotkeyPage<HotkeyEmbed>))]
[JsonSerializable(typeof(HotkeyDownload))]
[JsonSerializable(typeof(HotkeyPage<HotkeyDownload>))]
[JsonSerializable(typeof(HotkeyEvent))]
[JsonSerializable(typeof(HotkeyPage<HotkeyEvent>))]
[JsonSerializable(typeof(HotkeyUsagePage))]
[JsonSerializable(typeof(HotkeyUsage))]
[JsonSerializable(typeof(HotkeyAgentKey))]
[JsonSerializable(typeof(HotkeyPage<HotkeyAgentKey>))]
[JsonSerializable(typeof(CreateAgentKeyBody))]
[JsonSerializable(typeof(WebhookEndpointSettings))]
[JsonSerializable(typeof(HotkeyWebhookEndpoint))]
[JsonSerializable(typeof(HotkeyPage<HotkeyWebhookEndpoint>))]
[JsonSerializable(typeof(JsonElement))]
internal sealed partial class HotkeyJsonContext : JsonSerializerContext;
