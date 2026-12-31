# Guides

Task-oriented recipes for managing cloud browser profiles, human handoffs, live views, downloads, usage exports, browser-scoped keys, signed webhooks and offline tests with `Klyroo.Hotkey`. Each recipe states its goal, shows complete code and notes the edge cases. For initial setup, see [Getting started](getting-started.md).

- [Check the account behind a key](#check-the-account-behind-a-key)
- [Provision and reuse one browser per user](#provision-and-reuse-one-browser-per-user)
- [Manage browser lifecycle, locale and tabs](#manage-browser-lifecycle-locale-and-tabs)
- [Request a human handoff, renew links and manage sign-ins](#request-a-human-handoff-renew-links-and-manage-sign-ins)
- [Wait for the end of a handoff](#wait-for-the-end-of-a-handoff)
- [Verify and deduplicate signed webhook deliveries](#verify-and-deduplicate-signed-webhook-deliveries)
- [Know why a delivery is refused](#know-why-a-delivery-is-refused)
- [Store an event or send it to a queue](#store-an-event-or-send-it-to-a-queue)
- [Manage webhook endpoints programmatically](#manage-webhook-endpoints-programmatically)
- [Configure origins and embed a live view](#configure-origins-and-embed-a-live-view)
- [Stream browser downloads and usage exports](#stream-browser-downloads-and-usage-exports)
- [Read a list page by page](#read-a-list-page-by-page)
- [Issue and revoke browser-scoped agent keys](#issue-and-revoke-browser-scoped-agent-keys)
- [Change the address, the retries and the limits](#change-the-address-the-retries-and-the-limits)
- [Handle rate limits and transient errors](#handle-rate-limits-and-transient-errors)
- [Trace, measure and log the calls](#trace-measure-and-log-the-calls)
- [Test workflows without network calls](#test-workflows-without-network-calls)

## Check the account behind a key

Goal: verify at startup that the API key works and belongs to the workspace you expect, before any user depends on it.

```csharp
HotkeyAccount account = await hotkey.GetAccountAsync(cancellationToken);
HotkeyWorkspace workspace = await hotkey.GetWorkspaceAsync(cancellationToken);

if (workspace.Id != expectedWorkspaceId)
    throw new InvalidOperationException($"The Hotkey key of {account.Name} belongs to the workspace {workspace.Name}.");

var embedReady = workspace.EmbedOrigins?.Contains("https://app.example.com") == true;
```

`HotkeyAccount.Workspace` is the workspace of the account, and `GetWorkspaceAsync` reads the one the key acts on, with its settings. A key that Hotkey refuses throws a `HotkeyException`, see [Handle rate limits and transient errors](#handle-rate-limits-and-transient-errors). `HotkeyWorkspace.Plan` is the raw JSON Hotkey returns, so a field Hotkey adds to it is readable without a new version of this package.

## Provision and reuse one browser per user

Goal: keep one persistent cloud browser per authenticated user without creating duplicates on concurrent requests or retries.

Pass your stable user ID as `BrowserCreate.ExternalId` and a persisted operation key as `idempotencyKey`, then store the returned `HotkeyBrowser.Id` in your own user directory:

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

When Hotkey responds with `409 Conflict` (`browser_exists`) and `ExistingBrowserId`, `GetOrCreateBrowserAsync` fetches that browser with `GetBrowserAsync` and verifies that `existing.ExternalId == settings.ExternalId` before returning it. If the external ID no longer matches, it throws `InvalidDataException` instead of silently linking the wrong browser.

To list or page through all browsers in a workspace with filters, use `ListBrowsersAsync` for a single page or `EnumerateBrowsersAsync` to follow cursors automatically:

```csharp
var filter = new BrowserFilter(
    State: "awake",
    Metadata: new Dictionary<string, string> { ["tenant"] = tenantId });

await foreach (var active in hotkey.EnumerateBrowsersAsync(filter, cancellationToken))
{
    Console.WriteLine($"{active.Id} ({active.ExternalId}): {active.WaitingAsks} waiting ask(s)");
}
```

## Manage browser lifecycle, locale and tabs

Goal: wake a sleeping browser before running work, update its locale or metadata, inspect open tabs, and put it back to sleep when idle.

```csharp
// Wake the browser before automating or requesting a handoff on an existing tab.
var awake = await hotkey.WakeBrowserAsync(browserId, $"wake:{operationId}", cancellationToken);

// Update timezone, accepted languages or metadata. Pass null for a metadata value to clear that key.
var updated = await hotkey.UpdateBrowserAsync(
    browserId,
    new BrowserUpdate(
        TimeZone: "America/New_York",
        Languages: ["en-US", "fr-FR"],
        Metadata: new Dictionary<string, string?> { ["plan"] = "pro", ["legacy_tag"] = null }),
    $"update:{operationId}",
    cancellationToken);

// Inspect open tabs to choose a tab number for a handoff.
var tabs = await hotkey.ListTabsAsync(browserId, limit: 25, cancellationToken: cancellationToken);
foreach (var tab in tabs.Data)
{
    Console.WriteLine($"Tab {tab.Id}: {tab.Title} ({tab.Url}) [{tab.State}]");
}

// Put the browser to sleep when the job finishes, or delete it when offboarding a user.
await hotkey.SleepBrowserAsync(browserId, $"sleep:{operationId}", cancellationToken);
```

Each `HotkeyTab.Id` is the number to pass as `AskCreate.Tab`.

`DeleteBrowserAsync(browserId)` is never retried automatically; check `HotkeyBrowserDeletion.Deleted` and remove the browser mapping from your database once deleted.

## Request a human handoff, renew links and manage sign-ins

Goal: let the authorized user complete a login, MFA challenge or approval step in their own browser session without sharing credentials with your backend.

Resolve `browserId` from your server-side user mapping, then call `CreateAskAsync`. Provide **either** a positive `Tab` number **or** an absolute HTTP/HTTPS `Url` without embedded credentials — never both:

```csharp
var ask = await hotkey.CreateAskAsync(
    new AskCreate(
        Browser: browserId,
        Reason: "Confirm the wire transfer in your banking portal",
        Url: new Uri("https://bank.example.com/approvals"),
        TimeoutMinutes: 15,
        ReturnUrl: new Uri("https://app.example.com/transfers/pending"),
        SaveSignIn: true),
    idempotencyKey: handoffOperationId,
    cancellationToken: cancellationToken);
```

- **Deliver `ask.Link` only to the authenticated user** who owns `browserId`. Never log `ask.Link` (the `HotkeyAsk` class is not a `record`, so `ToString()` does not print the link).
- **Renew an expired link** while the ask is still pending: `var renewed = await hotkey.RenewAskLinkAsync(ask.Id, renewOperationId, cancellationToken);`. Renewing invalidates the previous link.
- **Cancel an open ask** if the user abandons the flow: `await hotkey.CancelAskAsync(ask.Id, note: "Cancelled by operator", cancelOperationId, cancellationToken);`.
- **Inspect or forget saved sign-ins** when a user disconnects an integration. A `HotkeySignIn` names the site, the user name and the last use, and holds no password:

```csharp
var signIns = await hotkey.ListSignInsAsync(browserId, limit: 50, cancellationToken: cancellationToken);
foreach (var entry in signIns.Data)
{
    if (entry.Site.Equals("bank.example.com", StringComparison.OrdinalIgnoreCase))
        await hotkey.ForgetSignInAsync(browserId, entry.Id, cancellationToken);
}
```

## Wait for the end of a handoff

Goal: in a console tool, a one-off job or a test, continue when the person has finished.

```csharp
using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
limit.CancelAfter(TimeSpan.FromMinutes(15));

HotkeyAsk ended = await hotkey.WaitForAskAsync(ask.Id, cancellationToken: limit.Token);
if (ended.Status != "done")
    throw new InvalidOperationException($"The handoff ended as {ended.Status}: {ended.Note}");
```

`WaitForAskAsync` reads the ask every 2 seconds until it is no longer pending, then returns it. Pass a `pollInterval` of one second or more to change the pace. Without a limit, it waits as long as the ask stays open. A cancelled wait leaves the ask open: end it with `CancelAskAsync`.

On a server, prefer the signed webhook below. It holds no request open and survives a restart.

## Verify and deduplicate signed webhook deliveries

Goal: authenticate incoming Hotkey deliveries before JSON parsing and ensure duplicate deliveries never advance a workflow twice.

Read the raw HTTP request bytes before any JSON binder touches the body, then pass them with `Hotkey-Signature` and your webhook endpoint secret to `HotkeyWebhook.VerifyAndRead`:

```csharp
app.MapPost("/webhooks/hotkey", async (
    HttpRequest request,
    IConfiguration config,
    IWorkflowQueue queue,
    CancellationToken cancellationToken) =>
{
    using var buffer = new MemoryStream();
    await request.Body.CopyToAsync(buffer, cancellationToken);

    var signature = request.Headers["Hotkey-Signature"].ToString();
    var secret = config["Hotkey:WebhookSecret"]
        ?? throw new InvalidOperationException("Missing Hotkey:WebhookSecret.");

    var delivery = HotkeyWebhook.VerifyAndRead(buffer.ToArray(), signature, secret);
    if (delivery is null)
        return Results.Unauthorized();

    // Deduplicate on delivery.Id in durable storage (e.g., UNIQUE index on webhook_events.id).
    var inserted = await queue.TryEnqueueOnceAsync(delivery, cancellationToken);
    return Results.Ok(new { accepted = true, duplicate = !inserted });
});
```

`VerifyAndRead` returns `null` if:
- `Hotkey-Signature` does not match `t=<unix_seconds>` followed by one to eight `,v1=<64_hex_chars>` entries.
- The timestamp is more than **300 seconds (5 minutes)** behind or ahead of `now`.
- The HMAC-SHA256 digest over `"<timestamp>." + rawBody` matches none of the `v1` signatures in a constant-time comparison (`CryptographicOperations.FixedTimeEquals`).
- The JSON body is invalid or lacks a non-empty `id` or `type`.

Always return a `2xx` status as soon as `delivery.Id` is durably recorded, and run slow downstream work in a background worker.

To rotate the webhook secret without rejecting deliveries, pass both secrets for the length of the switch, then drop the old one:

```csharp
string[] secrets = [config["Hotkey:WebhookSecret"]!, config["Hotkey:PreviousWebhookSecret"]!];
var delivery = HotkeyWebhook.VerifyAndRead(buffer.ToArray(), signature, secrets);
```

A delivery is accepted if any of the secrets produced any of the `v1` signatures in the header.

You do not have to copy the body yourself. `VerifyAndReadAsync` takes the stream, checks the header before it reads anything, and stops at `maxBodyBytes` (1 MiB by default):

```csharp
var delivery = await HotkeyWebhook.VerifyAndReadAsync(
    request.Body, request.Headers["Hotkey-Signature"], secret, cancellationToken: cancellationToken);
```

If you read the body with a `PipeReader`, pass its `ReadOnlySequence<byte>` to `VerifyAndRead`: the segments are hashed and parsed in place.

## Know why a delivery is refused

Goal: tell a wrong secret from a wrong clock when deliveries are refused in production.

`TryVerifyAndRead` makes the same checks as `VerifyAndRead` and also gives a `HotkeyWebhookFailure`:

```csharp
if (!HotkeyWebhook.TryVerifyAndRead(rawBody, signature, secret, out var delivery, out HotkeyWebhookFailure failure))
{
    logger.LogWarning("Hotkey delivery refused: {Failure}", failure);
    return Results.Unauthorized();
}
```

| Value | What to look at |
| :--- | :--- |
| `MissingSignature` | The request does not come from Hotkey, or a proxy removed the `Hotkey-Signature` header. |
| `MalformedSignature` | The header is not `t=<unix seconds>` with one to eight `v1` signatures. |
| `TimestampOutsideWindow` | The clock of the server is wrong, or an old delivery was sent again. |
| `SignatureMismatch` | The secret is that of another endpoint, or something changed the body before the check. |
| `InvalidEvent` | The signature is right, but the body has no event ID or type. |

Log the reason, but answer the same `401` for all of them: the detail would help someone who forges deliveries.

## Store an event or send it to a queue

Goal: keep a verified event, and read it back in a worker, with NativeAOT too.

`HotkeyJsonContext` is the source-generated `System.Text.Json` context of the models:

```csharp
string json = JsonSerializer.Serialize(delivery, HotkeyJsonContext.Default.HotkeyEvent);
HotkeyEvent? stored = JsonSerializer.Deserialize(json, HotkeyJsonContext.Default.HotkeyEvent);
```

`HotkeyJsonContext.Default` uses the snake_case names of the Hotkey API. To return a model from a minimal API published with NativeAOT, add it to the chain of the app, which then uses the names of the app:

```csharp
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolverChain.Add(HotkeyJsonContext.Default));
```

The JSON of a `HotkeyAsk`, a `HotkeyEmbed`, a `HotkeyAgentKey` or a `HotkeyWebhookEndpoint` holds its link, token or secret. Do not log it, and send a client only the fields it needs.

## Manage webhook endpoints programmatically

Goal: register, inspect, rotate or remove webhook endpoints from deployment tooling or an admin service.

```csharp
var endpoint = await hotkey.CreateWebhookEndpointAsync(
    new WebhookEndpointSettings(
        Url: new Uri("https://api.example.com/webhooks/hotkey"),
        Events: ["ask.done", "ask.expired", "ask.cancelled", "download.ready"],
        Description: "Production workflow receiver"),
    idempotencyKey: "webhook:prod-v1",
    cancellationToken: cancellationToken);

// Store endpoint.Secret in your secret manager immediately; it is returned on creation.
```

Webhook URLs are validated client-side before sending: they must use `https://` with no embedded credentials (`user:pass@`) and no `#fragment`. Use `ListWebhookEndpointsAsync`, `GetWebhookEndpointAsync`, `UpdateWebhookEndpointAsync` and `DeleteWebhookEndpointAsync` to manage existing endpoints.

## Configure origins and embed a live view

Goal: show an authorized browser inside your web app for read-only observation or interactive takeover.

First allow your application origin on the Hotkey workspace, then mint a short-lived embed for the user's browser:

```csharp
await hotkey.UpdateWorkspaceAsync(
    new WorkspaceUpdate(EmbedOrigins: ["https://app.example.com"]),
    idempotencyKey: "workspace:embed-origins:v1",
    cancellationToken: cancellationToken);

var embed = await hotkey.CreateEmbedAsync(
    browserId,
    new EmbedCreate(
        Origins: ["https://app.example.com"],
        Sites: ["reports.example.com"],
        ExpiresIn: 600,
        Mode: "view"),
    cancellationToken);
```

- `Mode` defaults to `"view"` (read-only); pass `"interact"` only when the user is authorized to control the remote browser.
- `ExpiresIn` must be between `30` and `86400` seconds, and `Sites` accepts at most 3 entries.
- `CreateEmbedAsync` is **never automatically retried** because every call mints a new token.
- Call `RevokeEmbedAsync(embed.Id)` as soon as the user closes the modal or signs out.

See the [Hotkey embed contract](https://docs.hotkey.so/embed) for iframe attributes and origin enforcement.

## Stream browser downloads and usage exports

Goal: copy files captured in a cloud browser (such as generated PDFs or CSV exports) or workspace usage reports into durable storage without buffering whole files in memory.

```csharp
var downloads = await hotkey.ListDownloadsAsync(browserId, limit: 20, cancellationToken: cancellationToken);
foreach (var file in downloads.Data)
{
    var path = Path.Combine(downloadDir, $"{file.Id}.bin");
    await hotkey.DownloadToFileAsync(file.Id, path, overwrite: true, cancellationToken);
}
```

`DownloadToFileAsync` never leaves half a file under the final name. It writes a temporary `.part` file in the same folder, flushes it to the disk, then moves it into place in one step. If the connection drops, the disk is full or you cancel, the `.part` file is deleted and a file that was already there keeps its content. Without `overwrite: true`, an existing file throws an `IOException` before any request. The folder must exist.

Each `HotkeyDownload` also gives the original `Name`, the `MediaType`, the `SizeBytes` and when the stored file `Expires`. The name comes from the site the browser visited: show it, but do not build a path from it, which is why the sample names the files after `Id`.

To pass a file on without storing it, open it. `OpenDownloadStreamAsync` reads the metadata, then returns a `HotkeyDownloadStream`: a read-only stream over the response, with the metadata in `Download`:

```csharp
app.MapGet("/files/{downloadId}", async (string downloadId, HotkeyClient hotkey, CancellationToken cancellationToken) =>
{
    // Check first that this download belongs to the signed-in user.
    HotkeyDownloadStream file = await hotkey.OpenDownloadStreamAsync(downloadId, cancellationToken);
    return Results.Stream(file, "application/octet-stream", fileDownloadName: file.Download.Name);
});
```

ASP.NET Core disposes the stream after the answer. Anywhere else, dispose it yourself (`await using`), because it holds a connection.

To write into a stream of your own, such as a blob upload, use `CopyDownloadToAsync` or `CopyUsageCsvToAsync`. They leave the stream open. If the copy fails, a stream that can seek gets back the length and the position it had, so nothing partial is left at its end. A stream that cannot seek, such as a network stream, can keep partial bytes.

To query structured usage metrics or export usage as CSV:

```csharp
var usage = await hotkey.GetUsageAsync(
    from: new DateOnly(2026, 11, 1),
    to: new DateOnly(2026, 11, 30),
    groupByExternalId: true,
    cancellationToken: cancellationToken);

foreach (HotkeyUsage row in usage.Data)
{
    Console.WriteLine($"{row.ExternalId ?? row.Browser?.Id}: {row.AwakeMinutes} min awake, {row.Asks} asks, {row.DownloadBytes} bytes");
}

await hotkey.ExportUsageCsvToFileAsync(
    "usage-november.csv",
    from: new DateOnly(2026, 11, 1),
    to: new DateOnly(2026, 11, 30),
    overwrite: true,
    cancellationToken: cancellationToken);
```

`ExportUsageCsvToFileAsync` writes the file the same way as `DownloadToFileAsync`.

`GetUsageAsync` returns a `HotkeyUsagePage`: the rows, the period (`From` and `To`) and `Total`, the totals as the raw JSON Hotkey returns. A row is about one browser (a `HotkeyBrowserRef`, with its ID, name and external ID), or about one external ID with `groupByExternalId: true`.

## Read a list page by page

Goal: read a list that is longer than one page.

To read all of it, use the `Enumerate...Async` method next to each `List...Async`. It requests the next page when the current one is used up:

```csharp
await foreach (HotkeyDownload file in hotkey.EnumerateDownloadsAsync(browserId, cancellationToken))
    Console.WriteLine($"{file.Name}: {file.State}");
```

There is one for browsers, tabs, asks, saved sign-ins, embeds, downloads, events, agent keys and webhook endpoints. Events come oldest first, so you can go on from the last one you handled. This is also a way to catch up on webhook deliveries you missed:

```csharp
await foreach (HotkeyEvent item in hotkey.EnumerateEventsAsync(after: lastEventId, cancellationToken: cancellationToken))
    lastEventId = item.Id; // handle it, then save the ID
```

To control the pages yourself, for a "next page" button for example, use `List...Async`. It returns a `HotkeyPage<T>`: the items in `Data`, whether more follow in `HasMore`, and the cursor of the next page in `NextCursor`. A page holds at most 100 items. Pass the cursor as `after`:

```csharp
string? cursor = null;
do
{
    HotkeyPage<HotkeyDownload> page = await hotkey.ListDownloadsAsync(browserId, limit: 100, after: cursor, cancellationToken: cancellationToken);
    foreach (var file in page.Data) Console.WriteLine($"{file.Name}: {file.State}");
    cursor = page.HasMore ? page.NextCursor : null;
}
while (cursor is not null);
```

`GetUsageAsync` has no `Enumerate` method, because each page also has totals. It takes the same `after` and returns the same three members.

## Issue and revoke browser-scoped agent keys

Goal: enforce least privilege so a worker running automation for one user cannot access any other user's browser or workspace settings.

Keep your workspace API key restricted to the provisioning service. For per-user workers, mint a browser-scoped key and revoke it when the session or integration ends:

```csharp
var scopedKey = await hotkey.CreateBrowserAgentKeyAsync(
    browserId,
    name: $"user-{userId}-sync-worker",
    idempotencyKey: keyOperationId,
    cancellationToken: cancellationToken);

// Pass scopedKey.Secret to a per-user worker HttpClient (never log it or send it to a browser client).
// Later, when revoking access:
await hotkey.RevokeAgentKeyAsync(scopedKey.Id, cancellationToken);
```

## Change the address, the retries and the limits

Goal: send the requests through a gateway or to a local stand-in, and fit the retries to the job.

`AddKlyrooHotkey` takes a second function that changes the `HotkeyClientOptions`. It receives the service provider, so it can read your configuration:

```csharp
builder.Services.AddKlyrooHotkey(
    services => services.GetRequiredService<IConfiguration>()["Hotkey:ApiKey"]
        ?? throw new InvalidOperationException("Missing server setting Hotkey:ApiKey."),
    (services, options) =>
    {
        if (services.GetRequiredService<IConfiguration>()["Hotkey:BaseAddress"] is { Length: > 0 } address)
            options.BaseAddress = new Uri(address);
        options.MaxRetries = 4;
        options.MaxRetryDelay = TimeSpan.FromMinutes(1);
    });
```

Without dependency injection, pass the options to the constructor: `new HotkeyClient(http, apiKey, new HotkeyClientOptions { MaxRetries = 0 })`.

| Option | Default | What it does |
| :--- | :--- | :--- |
| `BaseAddress` | `https://console.hotkey.so/v1/` | The root of the API. It must use HTTPS, except on this machine (`localhost`, `127.0.0.1`, `[::1]`). |
| `AllowInsecureBaseAddress` | `false` | Accepts plain HTTP to another machine. The API key then travels unencrypted, so set it only where something else encrypts the traffic. |
| `MaxRetries` | 2 | How many times a request that is safe to repeat is sent again, from 0 to 10. Deletes and `CreateEmbedAsync` are always sent once. |
| `MaxRetryDelay` | 30 seconds | The longest wait before a retry. If Hotkey asks for more, the call throws with `HotkeyException.RetryAfter`. |
| `MaxResponseBytes` | 16 MiB | The largest JSON answer that is read. |
| `TimeProvider` | `TimeProvider.System` | The clock of the delays, for your tests. |

The address is checked when the client is created, and the values are copied: a later change of the options has no effect. If you add a retry handler of your own to the HTTP client, set `MaxRetries` to 0, or both retry.

## Handle rate limits and transient errors

Goal: distinguish short transient faults (which `HotkeyClient` retries automatically) from longer rate limits or domain conflicts that your job queue should handle.

```csharp
try
{
    var ask = await hotkey.CreateAskAsync(settings, idempotencyKey, cancellationToken);
}
catch (HotkeyException ex) when (ex.StatusCode == HttpStatusCode.TooManyRequests && ex.RetryAfter is { } wait)
{
    // Hotkey asked for more than MaxRetryDelay (30s); reschedule in your background queue instead of blocking the request thread.
    await jobQueue.ScheduleRetryAsync(jobId, delay: wait, cancellationToken);
}
catch (HotkeyException ex)
{
    logger.LogWarning(ex, "Hotkey call failed with {Code} (HTTP {Status}, Request-Id {RequestId})",
        ex.Code, ex.StatusCode, ex.RequestId);
    throw;
}
```

## Trace, measure and log the calls

Goal: see how long the calls take, how often they are retried and why they fail, without writing a secret to your telemetry.

`HotkeyDiagnostics` has the two names to listen to. With the `OpenTelemetry.Extensions.Hosting` package:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource(HotkeyDiagnostics.ActivitySourceName))
    .WithMetrics(metrics => metrics.AddMeter(HotkeyDiagnostics.MeterName));
```

| What | Name | Tags |
| :--- | :--- | :--- |
| One activity per operation, with its retries | `Hotkey GetBrowser`, `Hotkey CreateAsk`... | `hotkey.operation`, `http.response.status_code`, `http.request.resend_count`, and on a failure `error.type`, `hotkey.error_code`, `hotkey.request_id` |
| Histogram, in seconds | `hotkey.client.operation.duration` | `hotkey.operation`, `http.response.status_code`, `error.type` |
| Counter | `hotkey.client.retries` | `hotkey.operation`, `error.type` |

`error.type` is the HTTP status of a refused request, or the type of the exception. `GetOrCreateBrowserAsync` can show as `CreateBrowser` then `GetBrowser`, `OpenDownloadStreamAsync` as `GetDownload` then `OpenDownloadStream`, and an enumeration shows as one operation per page.

A client from `AddKlyrooHotkey` also writes to the log category `Klyroo.Hotkey.HotkeyClient`: a success at the debug level, a retry at the information level and a failure as a warning. If you create the client yourself, pass an `ILogger<HotkeyClient>` as the last argument of the constructor.

None of the three holds an API key, a link, a token, a user or resource ID, an address, or the content of a request, an answer or an exception message. The request ID is there so that you can give it to Hotkey support. .NET traces and logs the HTTP requests on its own, under `System.Net.Http`: those entries have the path of the request, so they show resource IDs.

If nobody listens, nothing is timed and no activity or tag is created.

## Test workflows without network calls

Goal: unit test browser provisioning, conflict recovery, error handling and webhook verification deterministically with zero network traffic.

`HotkeyClient` takes a plain `HttpClient`, so tests inject an `HttpMessageHandler` stub; `HotkeyWebhook.VerifyAndRead` accepts an explicit `now` clock:

```csharp
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Klyroo.Hotkey;

using var http = new HttpClient(new StubHandler((req, _) =>
    Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StringContent("""{"id":"brw_1","external_id":"user_1","state":"awake"}""", Encoding.UTF8, "application/json")
    })));

var client = new HotkeyClient(http, "hk_test_key");
var browser = await client.GetBrowserAsync("brw_1");

var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
var rawBody = """{"id":"evt_1","type":"ask.done","created":"2026-11-28T12:00:00Z","data":{}}"""u8.ToArray();
var signingInput = Encoding.UTF8.GetBytes("1800000000.").Concat(rawBody).ToArray();
var sig = "t=1800000000,v1=" + Convert.ToHexStringLower(HMACSHA256.HashData("whsec_test"u8, signingInput));

var verified = HotkeyWebhook.VerifyAndRead(rawBody, sig, "whsec_test", now);
Assert.Equal("evt_1", verified?.Id);
```

To test a service of yours rather than the HTTP exchange, let it depend on `IHotkeyClient`. `AddKlyrooHotkey` registers it next to `HotkeyClient`, with the same operations:

```csharp
public sealed class HandoffService(IHotkeyClient hotkey)
{
    public async Task<bool> NeedsAttentionAsync(string browserId, CancellationToken cancellationToken) =>
        (await hotkey.GetBrowserAsync(browserId, cancellationToken)).WaitingAsks > 0;
}
```

A mocking library then gives the answers. With [NSubstitute](https://nsubstitute.github.io/):

```csharp
var hotkey = Substitute.For<IHotkeyClient>();
hotkey.GetBrowserAsync("brw_1", Arg.Any<CancellationToken>())
    .Returns(new HotkeyBrowser("brw_1", "Ada", "user_1", "awake", "idle", WaitingAsks: 1, null, null, null));

Assert.True(await new HandoffService(hotkey).NeedsAttentionAsync("brw_1", CancellationToken.None));
```

The interface gains a member each time the client gains an operation, so a class that implements it by hand can need a change after an update. In a test of the whole app, register your own `IHotkeyClient`: `AddKlyrooHotkey` keeps a registration that is already there.
