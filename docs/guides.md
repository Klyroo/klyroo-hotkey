# Guides

Task-oriented recipes for managing cloud browser profiles, human handoffs, live views, downloads, signed webhooks and tests with `Klyroo.Hotkey`. For initial setup, see [Getting started](getting-started.md).

## Reuse a browser per user

Use the stable ID of the authenticated user as `BrowserCreate.ExternalId` and persist the returned `HotkeyBrowser.Id` in your account table. Supply a stable `idempotencyKey` when retrying a provisioning operation with the same request body:

```csharp
var browser = await hotkey.GetOrCreateBrowserAsync(
    new BrowserCreate(
        ExternalId: userId,
        TimeZone: "Europe/Paris",
        Languages: ["fr-FR"],
        Metadata: new Dictionary<string, string> { ["tenant"] = tenantId }),
    idempotencyKey: provisioningOperationId,
    cancellationToken: cancellationToken);
```

If Hotkey responds with `409 Conflict` (`browser_exists`) and an `ExistingBrowserId`, `GetOrCreateBrowserAsync` fetches that browser and verifies that its `ExternalId` still matches `settings.ExternalId` before returning it.

You can also page through existing browsers with `EnumerateBrowsersAsync` or manage lifecycle states with `WakeBrowserAsync`, `SleepBrowserAsync`, `UpdateBrowserAsync`, `ListTabsAsync` and `DeleteBrowserAsync`.

## Hand a step to a person

Resolve the browser ID from your server-side user mapping before calling `CreateAskAsync`. Supply **either** an existing `Tab` number or an absolute HTTP/HTTPS `Url` (never both):

```csharp
var ask = await hotkey.CreateAskAsync(
    new AskCreate(
        Browser: browserId,
        Reason: "Confirm the wire transfer in your banking portal",
        Url: new Uri("https://bank.example.com/approvals"),
        TimeoutMinutes: 15,
        SaveSignIn: true),
    idempotencyKey: handoffOperationId,
    cancellationToken: cancellationToken);
```

- Deliver `ask.Link` only to the authorized user.
- If a pending link expires before the user opens it, call `RenewAskLinkAsync(ask.Id, renewOperationId)` to mint a fresh link and invalidate the previous one.
- Call `CancelAskAsync(ask.Id, note: "Cancelled by operator")` to cancel an open request.
- Call `GetAskAsync(ask.Id)` to inspect state on demand, or wait for the signed webhook event.
- Inspect saved sign-in metadata with `ListSignInsAsync(browserId)` and remove one with `ForgetSignInAsync(browserId, signInId)`.

## Verify and deduplicate webhook deliveries

Read the exact HTTP request bytes before any JSON parser touches the body, and pass them with the `Hotkey-Signature` header and your endpoint secret to `HotkeyWebhook.VerifyAndRead`:

```csharp
var delivery = HotkeyWebhook.VerifyAndRead(rawBody, signatureHeader, webhookSecret);
if (delivery is null)
    return Results.Unauthorized();
```

`VerifyAndRead` returns `null` when the signature format is invalid, the timestamp is outside the 5-minute window, the HMAC-SHA256 digest does not match in constant time, or the JSON event lacks an `Id` or `Type`.

Record `delivery.Id` in durable storage (database unique constraint or durable queue) before processing so retries are idempotent, then return a `2xx` response. Match `delivery.Browser?.Id` against your server-side ownership table before advancing a workflow.

You can manage endpoints programmatically with `CreateWebhookEndpointAsync`, `ListWebhookEndpointsAsync`, `GetWebhookEndpointAsync`, `UpdateWebhookEndpointAsync` and `DeleteWebhookEndpointAsync`. Webhook URLs must use `https` without embedded credentials or fragments.

## Embed a live view

First allow your application's origin in the Hotkey workspace (`UpdateWorkspaceAsync(new WorkspaceUpdate(EmbedOrigins: ["https://app.example.com"]))`). Then create a short-lived embed for the user's authorized browser:

```csharp
var embed = await hotkey.CreateEmbedAsync(
    browserId,
    new EmbedCreate(
        Origins: ["https://app.example.com"],
        ExpiresIn: 600,
        Mode: "view"),
    cancellationToken);
```

- `Mode` defaults to `"view"` (read-only); pass `"interact"` only when the user should control the remote browser directly.
- `ExpiresIn` must be between `30` and `86400` seconds, and `Sites` accepts at most 3 entries.
- `CreateEmbedAsync` is never automatically retried because every request mints a new token.
- Call `RevokeEmbedAsync(embed.Id)` to end an active session early.

See the [Hotkey embed contract](https://docs.hotkey.so/embed) and [webhook delivery contract](https://docs.hotkey.so/webhooks).

## Stream browser downloads and usage exports

List downloads captured in a browser and stream their bytes directly into a writable `Stream` (such as a file or blob store):

```csharp
var downloads = await hotkey.ListDownloadsAsync(browserId, limit: 20, cancellationToken: cancellationToken);
foreach (var file in downloads.Data)
{
    await using var output = File.Create(Path.Combine(downloadDir, $"{file.Id}.bin"));
    await hotkey.CopyDownloadToAsync(file.Id, output, cancellationToken);
}
```

`CopyDownloadToAsync` and `CopyUsageCsvToAsync` leave the destination stream open. If a connection drops mid-transfer, partial bytes may already have been written, so write to a temporary file or buffer before committing.

To query structured usage metrics or stream a CSV export:

```csharp
var usage = await hotkey.GetUsageAsync(
    from: new DateOnly(2026, 11, 1),
    to: new DateOnly(2026, 11, 30),
    groupByExternalId: true,
    cancellationToken: cancellationToken);
```

## Issue browser-scoped keys

Keep your workspace API key restricted to the provisioning service. For operations that belong to a single user's browser, mint a browser-scoped key and revoke it when no longer needed:

```csharp
var key = await hotkey.CreateBrowserAgentKeyAsync(
    browserId,
    name: $"user-{userId}-worker",
    idempotencyKey: keyOperationId,
    cancellationToken: cancellationToken);

// Later, when revoking access:
await hotkey.RevokeAgentKeyAsync(key.Id, cancellationToken);
```

## Test workflows without network calls

`HotkeyClient` accepts any `HttpClient`, so unit tests can supply an `HttpMessageHandler` stub without touching the live Hotkey API:

```csharp
using var http = new HttpClient(new StubHandler());
var client = new HotkeyClient(http, "hk_test_key");
var account = await client.GetAccountAsync();
```

You can also test webhook verification deterministically by passing an explicit `now` timestamp to `HotkeyWebhook.VerifyAndRead(rawBody, signature, secret, now: fixedTime)`.
