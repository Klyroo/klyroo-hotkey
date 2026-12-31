# Klyroo.Hotkey API reference

> Generated from the compiled assemblies and their XML documentation. Do not edit by hand.

## Klyroo.Hotkey

Static classes and extensions (3) · Classes (9) · Records (19) · Interfaces (1) · Enums (1)

### Static classes and extensions

#### `HotkeyDiagnostics`

`Klyroo.Hotkey` · service

The names to listen to, to trace and measure the calls of `HotkeyClient`, for example with OpenTelemetry.

| Field | Type | Description |
| :--- | :--- | :--- |
| `const ActivitySourceName = "Klyroo.Hotkey"` | `string` | The name of the `ActivitySource`: one activity per operation, with its retries. |
| `const MeterName = "Klyroo.Hotkey"` | `string` | The name of the `Meter`, with `hotkey.client.operation.duration` (seconds) and `hotkey.client.retries`. |

#### `HotkeyServiceCollectionExtensions`

`Klyroo.Hotkey` · service

Registers `HotkeyClient` and `IHotkeyClient` in a dependency injection container.

| Method | Returns | Description |
| :--- | :--- | :--- |
| `static AddKlyrooHotkey(IServiceCollection services, Func<IServiceProvider, string> getApiKey)` | `IHttpClientBuilder` | Registers the server-side Hotkey client alongside the services of a host application, with the default settings. |
| `static AddKlyrooHotkey(IServiceCollection services, Func<IServiceProvider, string> getApiKey, Action<IServiceProvider, HotkeyClientOptions> configure)` | `IHttpClientBuilder` | Registers the server-side Hotkey client alongside the services of a host application, with your settings. |

#### `HotkeyWebhook`

`Klyroo.Hotkey` · service

Verifies signed Hotkey webhook deliveries before their JSON is parsed.

| Method | Returns | Description |
| :--- | :--- | :--- |
| `static TryVerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, string secret, out HotkeyEvent? delivery, out HotkeyWebhookFailure failure, DateTimeOffset? now = null)` | `bool` | Authenticates the raw body before parsing, and says why it is refused. |
| `static TryVerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, IReadOnlyList<string> secrets, out HotkeyEvent? delivery, out HotkeyWebhookFailure failure, DateTimeOffset? now = null)` | `bool` | Authenticates the raw body with any of several secrets before parsing, and says why it is refused. |
| `static TryVerifyAndRead(ReadOnlySequence<byte> rawBody, string? signature, string secret, out HotkeyEvent? delivery, out HotkeyWebhookFailure failure, DateTimeOffset? now = null)` | `bool` | Authenticates the raw body before parsing, and says why it is refused. |
| `static TryVerifyAndRead(ReadOnlySequence<byte> rawBody, string? signature, IReadOnlyList<string> secrets, out HotkeyEvent? delivery, out HotkeyWebhookFailure failure, DateTimeOffset? now = null)` | `bool` | Authenticates the raw body with any of several secrets before parsing, and says why it is refused. |
| `static VerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, string secret, DateTimeOffset? now = null)` | `HotkeyEvent?` | Authenticates the raw body before parsing. Use the verified event ID to deduplicate deliveries. |
| `static VerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, IReadOnlyList<string> secrets, DateTimeOffset? now = null)` | `HotkeyEvent?` | Authenticates the raw body with any of several secrets before parsing, for example the old and the new secret during a rotation. |
| `static VerifyAndRead(ReadOnlySequence<byte> rawBody, string? signature, string secret, DateTimeOffset? now = null)` | `HotkeyEvent?` | Authenticates a raw body held in several segments before parsing, without copying it into one array. |
| `static VerifyAndRead(ReadOnlySequence<byte> rawBody, string? signature, IReadOnlyList<string> secrets, DateTimeOffset? now = null)` | `HotkeyEvent?` | Authenticates a raw body held in several segments with any of several secrets before parsing, without copying it into one array. |
| `static VerifyAndReadAsync(Stream body, string? signature, string secret, DateTimeOffset? now = null, int maxBodyBytes = 1048576, CancellationToken cancellationToken = default)` | `Task<HotkeyEvent?>` | Reads a request body to its end, then authenticates it before parsing. |
| `static VerifyAndReadAsync(Stream body, string? signature, IReadOnlyList<string> secrets, DateTimeOffset? now = null, int maxBodyBytes = 1048576, CancellationToken cancellationToken = default)` | `Task<HotkeyEvent?>` | Reads a request body to its end, then authenticates it with any of several secrets before parsing. |

### Classes

#### `HotkeyAgentKey`

`Klyroo.Hotkey` · class

A Hotkey API key, such as one scoped to a single browser.

| Property | Type | Description |
| :--- | :--- | :--- |
| `Browser` (init) | `string?` | Gets the ID of the browser the key is scoped to, or null for a workspace key. |
| `Expires` (init) | `DateTimeOffset?` | Gets when the key expires, or null. |
| `Id` (required init) | `string` | Gets the key ID. |
| `Name` (required init) | `string` | Gets the display name of the key. |
| `Secret` (init) | `string?` | Gets the secret value of the key, returned on creation only. Never log it. |

#### `HotkeyAsk`

`Klyroo.Hotkey` · class

A request for a person to take over a browser (a human handoff).

| Property | Type | Description |
| :--- | :--- | :--- |
| `Browser` (required init) | `HotkeyBrowserRef` | Gets the browser the person takes over. |
| `Expires` (init) | `DateTimeOffset?` | Gets when the ask times out, or null. |
| `Id` (required init) | `string` | Gets the ask ID. |
| `Link` (init) | `Uri?` | Gets the expiring handoff link, or null. Deliver it only to the authorized user, and do not log it. |
| `LinkExpires` (init) | `DateTimeOffset?` | Gets when `HotkeyAsk.Link` expires, or null. |
| `Note` (init) | `string?` | Gets the note sent when the ask was resolved or cancelled, or null. |
| `Reason` (init) | `string?` | Gets what the person is asked to do, or null. |
| `SaveSignIn` (init) | `bool` | Gets whether the person is offered to save their sign-in. |
| `Status` (required init) | `string` | Gets the state of the ask, such as `"pending"`, `"done"`, `"cancelled"` or `"expired"`. |
| `Tab` (init) | `int` | Gets the number of the tab the ask targets. |

#### `HotkeyClient`

`Klyroo.Hotkey` · class

Server-side client for the Hotkey HTTP API. The caller owns the supplied HTTP client.

| Constructor | Description |
| :--- | :--- |
| `HotkeyClient(HttpClient http, string apiKey)` | Creates a client that sends its requests through `http`, with the default settings. |
| `HotkeyClient(HttpClient http, string apiKey, HotkeyClientOptions options, ILogger<HotkeyClient>? logger = null)` | Creates a client that sends its requests through `http`, with your settings. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `MaxResponseBytes` (get, set) | `long` | Gets or sets the largest successful JSON response body the client reads, in bytes. The default is 16 MiB. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `CancelAskAsync(string askId, string? note = null, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyAsk>` | Cancels an open ask (`POST /v1/asks/{id}/cancel`). |
| `CopyDownloadToAsync(string downloadId, Stream destination, CancellationToken cancellationToken = default)` | `Task` | Copies the content of a download into `destination` (`GET /v1/downloads/{id}/content`). |
| `CopyUsageCsvToAsync(Stream destination, DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, CancellationToken cancellationToken = default)` | `Task` | Copies usage metrics as CSV into `destination` (`GET /v1/usage` with `Accept: text/csv`). |
| `CreateAskAsync(AskCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyAsk>` | Asks a person to take over a browser, on one open tab or at one URL (`POST /v1/asks`). |
| `CreateBrowserAgentKeyAsync(string browserId, string name, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyAgentKey>` | Creates an API key scoped to one browser (`POST /v1/agent_keys`). |
| `CreateBrowserAsync(BrowserCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Creates a cloud browser (`POST /v1/browsers`). |
| `CreateEmbedAsync(string browserId, EmbedCreate settings, CancellationToken cancellationToken = default)` | `Task<HotkeyEmbed>` | Creates a short-lived live view of a browser, read-only or interactive (`POST /v1/browsers/{id}/embed`). |
| `CreateWebhookEndpointAsync(WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyWebhookEndpoint>` | Registers a webhook endpoint (`POST /v1/webhook_endpoints`). |
| `DeleteBrowserAsync(string browserId, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowserDeletion>` | Deletes a browser (`DELETE /v1/browsers/{id}`). |
| `DeleteDownloadAsync(string downloadId, CancellationToken cancellationToken = default)` | `Task` | Deletes a stored download (`DELETE /v1/downloads/{id}`). |
| `DeleteWebhookEndpointAsync(string endpointId, CancellationToken cancellationToken = default)` | `Task` | Deletes a webhook endpoint (`DELETE /v1/webhook_endpoints/{id}`). |
| `DownloadToFileAsync(string downloadId, string path, bool overwrite = false, CancellationToken cancellationToken = default)` | `Task` | Saves the content of a download as a file that is complete or absent, never half written (`GET /v1/downloads/{id}/content`). |
| `EnumerateAgentKeysAsync(string? browserId = null, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyAgentKey>` | Reads every agent key that matches, one page of 100 at a time (`GET /v1/agent_keys`). |
| `EnumerateAsksAsync(string? browserId = null, string? status = null, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyAsk>` | Reads every ask that matches, one page of 100 at a time (`GET /v1/asks`). |
| `EnumerateBrowsersAsync(BrowserFilter? filter = null, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyBrowser>` | Reads every browser that matches `filter`, one page of 100 at a time (`GET /v1/browsers`). |
| `EnumerateDownloadsAsync(string browserId, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyDownload>` | Reads every file downloaded in a browser, one page of 100 at a time (`GET /v1/browsers/{id}/downloads`). |
| `EnumerateEmbedsAsync(string browserId, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyEmbed>` | Reads every embed of a browser, one page of 100 at a time (`GET /v1/browsers/{id}/embeds`). |
| `EnumerateEventsAsync(string? browserId = null, string? type = null, string? after = null, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyEvent>` | Reads every event that matches, up to the last one so far, one page of 100 at a time (`GET /v1/events`). |
| `EnumerateSignInsAsync(string browserId, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeySignIn>` | Reads every sign-in saved in a browser, one page of 100 at a time (`GET /v1/browsers/{id}/sign_ins`). |
| `EnumerateTabsAsync(string browserId, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyTab>` | Reads every tab open in a browser, one page of 100 at a time (`GET /v1/browsers/{id}/tabs`). |
| `EnumerateWebhookEndpointsAsync(CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyWebhookEndpoint>` | Reads every webhook endpoint, one page of 100 at a time (`GET /v1/webhook_endpoints`). |
| `ExportUsageCsvToFileAsync(string path, DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, bool overwrite = false, CancellationToken cancellationToken = default)` | `Task` | Saves usage metrics as a CSV file that is complete or absent, never half written (`GET /v1/usage` with `Accept: text/csv`). |
| `ForgetSignInAsync(string browserId, string signInId, CancellationToken cancellationToken = default)` | `Task` | Removes a saved sign-in from a browser (`DELETE /v1/browsers/{id}/sign_ins/{signInId}`). |
| `GetAccountAsync(CancellationToken cancellationToken = default)` | `Task<HotkeyAccount>` | Reads the account that owns the API key, with its workspace (`GET /v1/account`). |
| `GetAskAsync(string askId, CancellationToken cancellationToken = default)` | `Task<HotkeyAsk>` | Reads one ask (`GET /v1/asks/{id}`). |
| `GetBrowserAsync(string browserId, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Reads one browser (`GET /v1/browsers/{id}`). |
| `GetDownloadAsync(string downloadId, CancellationToken cancellationToken = default)` | `Task<HotkeyDownload>` | Reads the metadata of one download (`GET /v1/downloads/{id}`). |
| `GetEmbedAsync(string embedId, CancellationToken cancellationToken = default)` | `Task<HotkeyEmbed>` | Reads one embed (`GET /v1/embeds/{id}`). |
| `GetOrCreateBrowserAsync(BrowserCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Creates a browser for `BrowserCreate.ExternalId`, or returns the one that already exists for it. |
| `GetUsageAsync(DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyUsagePage>` | Reads one page of usage metrics (`GET /v1/usage`). |
| `GetWebhookEndpointAsync(string endpointId, CancellationToken cancellationToken = default)` | `Task<HotkeyWebhookEndpoint>` | Reads one webhook endpoint (`GET /v1/webhook_endpoints/{id}`). |
| `GetWorkspaceAsync(CancellationToken cancellationToken = default)` | `Task<HotkeyWorkspace>` | Reads the workspace settings, plan and allowed embed origins (`GET /v1/workspace`). |
| `ListAgentKeysAsync(string? browserId = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyAgentKey>>` | Reads one page of agent keys (`GET /v1/agent_keys`). |
| `ListAsksAsync(string? browserId = null, string? status = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyAsk>>` | Reads one page of asks (`GET /v1/asks`). |
| `ListBrowsersAsync(BrowserFilter? filter = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyBrowser>>` | Reads one page of browsers (`GET /v1/browsers`). |
| `ListDownloadsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyDownload>>` | Reads one page of the files downloaded in a browser (`GET /v1/browsers/{id}/downloads`). |
| `ListEmbedsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyEmbed>>` | Reads one page of the embeds of a browser (`GET /v1/browsers/{id}/embeds`). |
| `ListEventsAsync(string? browserId = null, string? type = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyEvent>>` | Reads one page of events (`GET /v1/events`). |
| `ListSignInsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeySignIn>>` | Reads one page of the sign-ins saved in a browser (`GET /v1/browsers/{id}/sign_ins`). |
| `ListTabsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyTab>>` | Reads one page of the tabs open in a browser (`GET /v1/browsers/{id}/tabs`). |
| `ListWebhookEndpointsAsync(int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyWebhookEndpoint>>` | Reads one page of webhook endpoints (`GET /v1/webhook_endpoints`). |
| `OpenDownloadStreamAsync(string downloadId, CancellationToken cancellationToken = default)` | `Task<HotkeyDownloadStream>` | Opens a download to read it as it arrives, with its metadata (`GET /v1/downloads/{id}`, then `GET /v1/downloads/{id}/content`). |
| `RenewAskLinkAsync(string askId, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyAsk>` | Issues a new handoff link for an ask (`POST /v1/asks/{id}/link`). The previous link stops working. |
| `RevokeAgentKeyAsync(string keyId, CancellationToken cancellationToken = default)` | `Task` | Revokes an agent key (`DELETE /v1/agent_keys/{id}`). |
| `RevokeEmbedAsync(string embedId, CancellationToken cancellationToken = default)` | `Task` | Revokes an embed (`DELETE /v1/embeds/{id}`). |
| `SleepBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Puts a browser to sleep (`POST /v1/browsers/{id}/sleep`). |
| `UpdateBrowserAsync(string browserId, BrowserUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Updates the name, external ID, time zone, languages or metadata of a browser (`PATCH /v1/browsers/{id}`). |
| `UpdateWebhookEndpointAsync(string endpointId, WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyWebhookEndpoint>` | Updates the URL, event types or description of a webhook endpoint (`PATCH /v1/webhook_endpoints/{id}`). |
| `UpdateWorkspaceAsync(WorkspaceUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyWorkspace>` | Updates the workspace settings, such as phone alerts and embed origins (`PATCH /v1/workspace`). |
| `WaitForAskAsync(string askId, TimeSpan? pollInterval = null, CancellationToken cancellationToken = default)` | `Task<HotkeyAsk>` | Reads an ask again and again until it ends, and returns it (`GET /v1/asks/{id}`). |
| `WakeBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Wakes a sleeping browser (`POST /v1/browsers/{id}/wake`). |

#### `HotkeyClientOptions`

`Klyroo.Hotkey` · class

The settings of a `HotkeyClient`: where it sends its requests, how it retries them and how much it reads.

| Property | Type | Description |
| :--- | :--- | :--- |
| `AllowInsecureBaseAddress` (get, set) | `bool` | Gets or sets whether `HotkeyClientOptions.BaseAddress` may be a plain HTTP address of another machine. The default is false. |
| `BaseAddress` (get, set) | `Uri` | Gets or sets the address of the API. The default is `https://console.hotkey.so/v1/`. |
| `MaxResponseBytes` (get, set) | `long` | Gets or sets the largest successful JSON response body the client reads, in bytes. The default is 16 MiB. It is the first value of `HotkeyClient.MaxResponseBytes`. |
| `MaxRetries` (get, set) | `int` | Gets or sets how many times a request is sent again after a passing fault. The default is 2, and 0 turns retries off. |
| `MaxRetryDelay` (get, set) | `TimeSpan` | Gets or sets the longest delay the client waits before a retry. The default is 30 seconds. |
| `TimeProvider` (get, set) | `TimeProvider` | Gets or sets the clock of the retry delays. The default is `TimeProvider.System`. A test passes one it controls. |

#### `HotkeyDownloadStream`

`Klyroo.Hotkey` · class · inherits `Stream`

The content of a download, read as it arrives, with its metadata. Returned by `HotkeyClient.OpenDownloadStreamAsync`.

| Property | Type | Description |
| :--- | :--- | :--- |
| `CanRead` | `bool` | When overridden in a derived class, gets a value indicating whether the current stream supports reading. |
| `CanSeek` | `bool` | When overridden in a derived class, gets a value indicating whether the current stream supports seeking. |
| `CanWrite` | `bool` | When overridden in a derived class, gets a value indicating whether the current stream supports writing. |
| `Download` | `HotkeyDownload` | Gets the metadata of the download: its name, media type and size. |
| `Length` | `long` | Not supported. Read `HotkeyDownload.SizeBytes` of `HotkeyDownloadStream.Download`. |
| `Position` (get, set) | `long` | Not supported. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `Flush()` | `void` | Does nothing: the stream is read-only. |
| `Seek(long offset, SeekOrigin origin)` | `long` | Not supported. |
| `SetLength(long value)` | `void` | Not supported. |
| `Write(byte[] buffer, int offset, int count)` | `void` | Not supported. |

#### `HotkeyEmbed`

`Klyroo.Hotkey` · class

A short-lived live view of a browser.

| Property | Type | Description |
| :--- | :--- | :--- |
| `Browser` (required init) | `string` | Gets the ID of the browser it shows. |
| `EndedWhy` (init) | `string?` | Gets why it ended, or null while it is active. |
| `Expires` (init) | `DateTimeOffset?` | Gets when it expires, or null. |
| `Id` (required init) | `string` | Gets the embed ID. |
| `Mode` (init) | `string?` | Gets `"view"` or `"interact"`, or null. |
| `Origins` (init) | `IReadOnlyList<string>?` | Gets the origins allowed to embed it, or null. |
| `Sites` (init) | `IReadOnlyList<string>?` | Gets the sites it is restricted to, or null. |
| `Status` (required init) | `string` | Gets the state of the embed. |
| `Token` (init) | `string?` | Gets the embed token, or null. It is returned on creation. |
| `Url` (init) | `Uri?` | Gets the short-lived embed URL, or null. Deliver it only to the authorized user. |

#### `HotkeyException`

`Klyroo.Hotkey` · class · inherits `HttpRequestException`

The exception thrown when Hotkey answers with an error status, after any retries.

| Property | Type | Description |
| :--- | :--- | :--- |
| `Code` | `string?` | Gets the error code from the body (`error.code`), such as `browser_exists` or `idempotency_key_in_use`, or null. |
| `ExistingBrowserId` | `string?` | Gets the ID of the existing browser sent with a `409 browser_exists` conflict (`error.browser`), or null. |
| `RequestId` | `string?` | Gets the request ID from the `Request-Id` header, or else from the body (`error.request_id`), or null. |
| `RetryAfter` | `TimeSpan?` | Gets the delay Hotkey asked for before a retry, from the `Retry-After` header or the body (`error.retry_after`), or null. Never negative. |

#### `HotkeyJsonContext`

`Klyroo.Hotkey` · class · inherits `JsonSerializerContext`

The source-generated JSON metadata of the models, to store or send them without reflection, with NativeAOT too.

| Property | Type | Description |
| :--- | :--- | :--- |
| `AskCreate` | `JsonTypeInfo<AskCreate>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `Boolean` | `JsonTypeInfo<bool>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `BrowserCreate` | `JsonTypeInfo<BrowserCreate>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `BrowserUpdate` | `JsonTypeInfo<BrowserUpdate>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `DateTimeOffset` | `JsonTypeInfo<DateTimeOffset>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `static Default` | `HotkeyJsonContext` | The default `JsonSerializerContext` associated with a default `JsonSerializerOptions` instance. |
| `EmbedCreate` | `JsonTypeInfo<EmbedCreate>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyAccount` | `JsonTypeInfo<HotkeyAccount>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyAgentKey` | `JsonTypeInfo<HotkeyAgentKey>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyAsk` | `JsonTypeInfo<HotkeyAsk>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyBrowser` | `JsonTypeInfo<HotkeyBrowser>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyBrowserDeletion` | `JsonTypeInfo<HotkeyBrowserDeletion>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyBrowserRef` | `JsonTypeInfo<HotkeyBrowserRef>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyDownload` | `JsonTypeInfo<HotkeyDownload>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyEmbed` | `JsonTypeInfo<HotkeyEmbed>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyEvent` | `JsonTypeInfo<HotkeyEvent>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyPageHotkeyAgentKey` | `JsonTypeInfo<HotkeyPage<HotkeyAgentKey>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyPageHotkeyAsk` | `JsonTypeInfo<HotkeyPage<HotkeyAsk>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyPageHotkeyBrowser` | `JsonTypeInfo<HotkeyPage<HotkeyBrowser>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyPageHotkeyDownload` | `JsonTypeInfo<HotkeyPage<HotkeyDownload>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyPageHotkeyEmbed` | `JsonTypeInfo<HotkeyPage<HotkeyEmbed>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyPageHotkeyEvent` | `JsonTypeInfo<HotkeyPage<HotkeyEvent>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyPageHotkeySignIn` | `JsonTypeInfo<HotkeyPage<HotkeySignIn>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyPageHotkeyTab` | `JsonTypeInfo<HotkeyPage<HotkeyTab>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyPageHotkeyWebhookEndpoint` | `JsonTypeInfo<HotkeyPage<HotkeyWebhookEndpoint>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeySignIn` | `JsonTypeInfo<HotkeySignIn>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyTab` | `JsonTypeInfo<HotkeyTab>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyUsage` | `JsonTypeInfo<HotkeyUsage>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyUsagePage` | `JsonTypeInfo<HotkeyUsagePage>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyWebhookEndpoint` | `JsonTypeInfo<HotkeyWebhookEndpoint>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `HotkeyWorkspace` | `JsonTypeInfo<HotkeyWorkspace>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `Int32` | `JsonTypeInfo<int>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `Int64` | `JsonTypeInfo<long>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyDictionaryStringString` | `JsonTypeInfo<IReadOnlyDictionary<string, string>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListHotkeyAgentKey` | `JsonTypeInfo<IReadOnlyList<HotkeyAgentKey>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListHotkeyAsk` | `JsonTypeInfo<IReadOnlyList<HotkeyAsk>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListHotkeyBrowser` | `JsonTypeInfo<IReadOnlyList<HotkeyBrowser>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListHotkeyDownload` | `JsonTypeInfo<IReadOnlyList<HotkeyDownload>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListHotkeyEmbed` | `JsonTypeInfo<IReadOnlyList<HotkeyEmbed>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListHotkeyEvent` | `JsonTypeInfo<IReadOnlyList<HotkeyEvent>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListHotkeySignIn` | `JsonTypeInfo<IReadOnlyList<HotkeySignIn>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListHotkeyTab` | `JsonTypeInfo<IReadOnlyList<HotkeyTab>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListHotkeyUsage` | `JsonTypeInfo<IReadOnlyList<HotkeyUsage>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListHotkeyWebhookEndpoint` | `JsonTypeInfo<IReadOnlyList<HotkeyWebhookEndpoint>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `IReadOnlyListString` | `JsonTypeInfo<IReadOnlyList<string>>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `JsonElement` | `JsonTypeInfo<JsonElement>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `NullableBoolean` | `JsonTypeInfo<bool?>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `NullableDateTimeOffset` | `JsonTypeInfo<DateTimeOffset?>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `NullableInt32` | `JsonTypeInfo<int?>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `NullableInt64` | `JsonTypeInfo<long?>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `String` | `JsonTypeInfo<string>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `Uri` | `JsonTypeInfo<Uri>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `WebhookEndpointSettings` | `JsonTypeInfo<WebhookEndpointSettings>` | Defines the source generated JSON serialization contract metadata for a given type. |
| `WorkspaceUpdate` | `JsonTypeInfo<WorkspaceUpdate>` | Defines the source generated JSON serialization contract metadata for a given type. |

#### `HotkeyWebhookEndpoint`

`Klyroo.Hotkey` · class

A registered webhook endpoint.

| Property | Type | Description |
| :--- | :--- | :--- |
| `Description` (init) | `string?` | Gets the description, or null. |
| `Events` (required init) | `IReadOnlyList<string>` | Gets the event types sent to the endpoint. |
| `Id` (required init) | `string` | Gets the endpoint ID. |
| `LastDelivery` (init) | `JsonElement` | Gets the latest delivery attempt, as the raw JSON Hotkey returns. |
| `Secret` (init) | `string?` | Gets the signing secret to pass to `HotkeyWebhook.VerifyAndRead`, or null. It is returned on creation. |
| `Url` (required init) | `Uri` | Gets the HTTPS address that receives deliveries. |

### Records

#### `AskCreate`

`Klyroo.Hotkey` · record

The ask to create with `HotkeyClient.CreateAskAsync`. Set either `Tab` or `Url`, not both.

| Constructor | Description |
| :--- | :--- |
| `AskCreate(string Browser, string Reason, int? Tab = null, Uri? Url = null, int? TimeoutMinutes = null, Uri? ReturnUrl = null, bool SaveSignIn = false)` | The ask to create with `HotkeyClient.CreateAskAsync`. Set either `Tab` or `Url`, not both. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Browser` (init) | `string` | The ID of the browser the person takes over. |
| `Reason` (init) | `string` | What the person is asked to do. Must not be blank. |
| `ReturnUrl` (init) | `Uri?` | The address sent as `return_url`, or null. |
| `SaveSignIn` (init) | `bool` | Whether to offer the person to save their sign-in. |
| `Tab` (init) | `int?` | A positive number of an open tab. |
| `TimeoutMinutes` (init) | `int?` | How long the ask stays open, from 1 to 1440 minutes. When null, it is not sent. |
| `Url` (init) | `Uri?` | An absolute HTTP or HTTPS address without credentials, to open for the person. |

#### `BrowserCreate`

`Klyroo.Hotkey` · record

The browser to create with `HotkeyClient.CreateBrowserAsync` or `HotkeyClient.GetOrCreateBrowserAsync`. A null value is left out of the request.

| Constructor | Description |
| :--- | :--- |
| `BrowserCreate(string? Name = null, string? ExternalId = null, string? TimeZone = null, IReadOnlyList<string>? Languages = null, IReadOnlyDictionary<string, string>? Metadata = null)` | The browser to create with `HotkeyClient.CreateBrowserAsync` or `HotkeyClient.GetOrCreateBrowserAsync`. A null value is left out of the request. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `ExternalId` (init) | `string?` | Your own identifier for the browser, such as a user ID. Required by `HotkeyClient.GetOrCreateBrowserAsync`. |
| `Languages` (init) | `IReadOnlyList<string>?` | The languages of the browser, such as `"fr-FR"`. |
| `Metadata` (init) | `IReadOnlyDictionary<string, string>?` | Your own key-value pairs. |
| `Name` (init) | `string?` | The browser name. |
| `TimeZone` (init) | `string?` | The time zone of the browser, such as `"Europe/Paris"`. |

#### `BrowserFilter`

`Klyroo.Hotkey` · record

The filter of `HotkeyClient.ListBrowsersAsync` and `HotkeyClient.EnumerateBrowsersAsync`. A null value is not sent.

| Constructor | Description |
| :--- | :--- |
| `BrowserFilter(string? ExternalId = null, string? State = null, string? Search = null, IReadOnlyDictionary<string, string>? Metadata = null)` | The filter of `HotkeyClient.ListBrowsersAsync` and `HotkeyClient.EnumerateBrowsersAsync`. A null value is not sent. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `ExternalId` (init) | `string?` | Sent as the `external_id` query parameter. |
| `Metadata` (init) | `IReadOnlyDictionary<string, string>?` | Each pair is sent as a `metadata[key]=value` query parameter. |
| `Search` (init) | `string?` | Sent as the `q` query parameter. |
| `State` (init) | `string?` | Sent as the `state` query parameter, such as `"awake"`. |

#### `BrowserUpdate`

`Klyroo.Hotkey` · record

The browser values to change with `HotkeyClient.UpdateBrowserAsync`. A null value is left out of the request.

| Constructor | Description |
| :--- | :--- |
| `BrowserUpdate(string? Name = null, string? ExternalId = null, string? TimeZone = null, IReadOnlyList<string>? Languages = null, IReadOnlyDictionary<string, string?>? Metadata = null)` | The browser values to change with `HotkeyClient.UpdateBrowserAsync`. A null value is left out of the request. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `ExternalId` (init) | `string?` | The new external ID. |
| `Languages` (init) | `IReadOnlyList<string>?` | The new languages, such as `"en-US"`. |
| `Metadata` (init) | `IReadOnlyDictionary<string, string?>?` | The metadata keys to change. A key with a null value is sent as null, to clear that key. |
| `Name` (init) | `string?` | The new name. |
| `TimeZone` (init) | `string?` | The new time zone, such as `"America/New_York"`. |

#### `EmbedCreate`

`Klyroo.Hotkey` · record

The live view to create with `HotkeyClient.CreateEmbedAsync`.

| Constructor | Description |
| :--- | :--- |
| `EmbedCreate(IReadOnlyList<string>? Origins = null, IReadOnlyList<string>? Sites = null, int? ExpiresIn = null, string Mode = "view")` | The live view to create with `HotkeyClient.CreateEmbedAsync`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `ExpiresIn` (init) | `int?` | Its lifetime, from 30 to 86400 seconds. When null, it is not sent. |
| `Mode` (init) | `string` | `"view"` for a read-only view, or `"interact"` to let the person use the browser. |
| `Origins` (init) | `IReadOnlyList<string>?` | The origins allowed to embed it, or null. |
| `Sites` (init) | `IReadOnlyList<string>?` | The sites it is restricted to, at most 3, or null. |

#### `HotkeyAccount`

`Klyroo.Hotkey` · record

The account that owns the API key, returned by `HotkeyClient.GetAccountAsync`.

| Constructor | Description |
| :--- | :--- |
| `HotkeyAccount(string Id, string Name, bool Waiting, HotkeyWorkspace Workspace, string? Browser)` | The account that owns the API key, returned by `HotkeyClient.GetAccountAsync`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Browser` (init) | `string?` | The `browser` value Hotkey returns for the account, or null. |
| `Id` (init) | `string` | The account ID. |
| `Name` (init) | `string` | The account name. |
| `Waiting` (init) | `bool` | The `waiting` flag Hotkey returns for the account. |
| `Workspace` (init) | `HotkeyWorkspace` | The workspace of the account. |

#### `HotkeyBrowser`

`Klyroo.Hotkey` · record

A persistent cloud browser.

| Constructor | Description |
| :--- | :--- |
| `HotkeyBrowser(string Id, string Name, string? ExternalId, string State, string Agent, int WaitingAsks, string? TimeZone, IReadOnlyList<string>? Languages, IReadOnlyDictionary<string, string>? Metadata)` | A persistent cloud browser. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Agent` (init) | `string` | The `agent` value Hotkey returns for the browser. |
| `ExternalId` (init) | `string?` | Your own identifier for the browser, such as a user ID, or null. |
| `Id` (init) | `string` | The browser ID. |
| `Languages` (init) | `IReadOnlyList<string>?` | The languages of the browser, such as `"fr-FR"`, or null. |
| `Metadata` (init) | `IReadOnlyDictionary<string, string>?` | Your own key-value pairs, or null. |
| `Name` (init) | `string` | The browser name. |
| `State` (init) | `string` | The state of the browser, such as `"awake"`. |
| `TimeZone` (init) | `string?` | The time zone of the browser, such as `"Europe/Paris"`, or null. |
| `WaitingAsks` (init) | `int` | The number of asks waiting for a person. |

#### `HotkeyBrowserDeletion`

`Klyroo.Hotkey` · record

The result of `HotkeyClient.DeleteBrowserAsync`.

| Constructor | Description |
| :--- | :--- |
| `HotkeyBrowserDeletion(string Id, string? ExternalId, bool Deleted, string Status)` | The result of `HotkeyClient.DeleteBrowserAsync`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Deleted` (init) | `bool` | Whether the browser was deleted. |
| `ExternalId` (init) | `string?` | Your own identifier for the browser, or null. |
| `Id` (init) | `string` | The browser ID. |
| `Status` (init) | `string` | The `status` value Hotkey returns for the deletion. |

#### `HotkeyBrowserRef`

`Klyroo.Hotkey` · record

A short reference to a browser, inside an ask, an event or a usage row.

| Constructor | Description |
| :--- | :--- |
| `HotkeyBrowserRef(string Id, string? Name, string? ExternalId)` | A short reference to a browser, inside an ask, an event or a usage row. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `ExternalId` (init) | `string?` | Your own identifier for the browser, or null. |
| `Id` (init) | `string` | The browser ID. |
| `Name` (init) | `string?` | The browser name, or null. |

#### `HotkeyDownload`

`Klyroo.Hotkey` · record

A file downloaded in a browser.

| Constructor | Description |
| :--- | :--- |
| `HotkeyDownload(string Id, string Name, string? MediaType, long? SizeBytes, string State, DateTimeOffset? Expires)` | A file downloaded in a browser. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Expires` (init) | `DateTimeOffset?` | When the stored file expires, or null. |
| `Id` (init) | `string` | The download ID. |
| `MediaType` (init) | `string?` | The media type, or null. |
| `Name` (init) | `string` | The file name. |
| `SizeBytes` (init) | `long?` | The size in bytes, or null. |
| `State` (init) | `string` | The state of the download. |

#### `HotkeyEvent`

`Klyroo.Hotkey` · record

An event, from a verified webhook delivery or from `HotkeyClient.ListEventsAsync`.

| Constructor | Description |
| :--- | :--- |
| `HotkeyEvent(string Id, string Type, DateTimeOffset Created, HotkeyBrowserRef? Browser, JsonElement Data)` | An event, from a verified webhook delivery or from `HotkeyClient.ListEventsAsync`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Browser` (init) | `HotkeyBrowserRef?` | The browser the event is about, or null. |
| `Created` (init) | `DateTimeOffset` | When the event was created. |
| `Data` (init) | `JsonElement` | The event payload, as the raw JSON Hotkey sent. |
| `Id` (init) | `string` | The event ID. Use it to deduplicate deliveries. |
| `Type` (init) | `string` | The event type, such as `"ask.done"`. |

#### `HotkeyPage<T>`

`Klyroo.Hotkey` · record

One page of a cursor-paginated list.

| Constructor | Description |
| :--- | :--- |
| `HotkeyPage<T>(IReadOnlyList<T> Data, bool HasMore, string? NextCursor)` | One page of a cursor-paginated list. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Data` (init) | `IReadOnlyList<T>` | The items of this page. |
| `HasMore` (init) | `bool` | Whether more items follow this page. |
| `NextCursor` (init) | `string?` | The cursor to pass as `after` to read the next page, or null. |

#### `HotkeySignIn`

`Klyroo.Hotkey` · record

A sign-in saved in a browser. It holds no password.

| Constructor | Description |
| :--- | :--- |
| `HotkeySignIn(string Id, string Site, string? Username, string? SavedBy, DateTimeOffset? LastUsed)` | A sign-in saved in a browser. It holds no password. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Id` (init) | `string` | The saved sign-in ID. |
| `LastUsed` (init) | `DateTimeOffset?` | When it was last used, or null. |
| `SavedBy` (init) | `string?` | The `saved_by` value Hotkey returns, or null. |
| `Site` (init) | `string` | The site it signs in to. |
| `Username` (init) | `string?` | The user name, or null. |

#### `HotkeyTab`

`Klyroo.Hotkey` · record

A tab open in a browser.

| Constructor | Description |
| :--- | :--- |
| `HotkeyTab(int Id, string Title, Uri? Url, string State)` | A tab open in a browser. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Id` (init) | `int` | The tab number, to pass as `AskCreate.Tab`. |
| `State` (init) | `string` | The state of the tab. |
| `Title` (init) | `string` | The page title. |
| `Url` (init) | `Uri?` | The page address, or null. |

#### `HotkeyUsage`

`Klyroo.Hotkey` · record

The usage of one browser, or of one external ID when grouped by external ID.

| Constructor | Description |
| :--- | :--- |
| `HotkeyUsage(string? Id, string? ExternalId, HotkeyBrowserRef? Browser, long AwakeMinutes, long AgentCalls, long Asks, long Downloads, long DownloadBytes, long? StorageBytes)` | The usage of one browser, or of one external ID when grouped by external ID. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `AgentCalls` (init) | `long` | The number of agent calls. |
| `Asks` (init) | `long` | The number of asks. |
| `AwakeMinutes` (init) | `long` | The minutes the browser was awake. |
| `Browser` (init) | `HotkeyBrowserRef?` | The browser, or null. |
| `DownloadBytes` (init) | `long` | The bytes downloaded. |
| `Downloads` (init) | `long` | The number of downloads. |
| `ExternalId` (init) | `string?` | The external ID, or null. |
| `Id` (init) | `string?` | The row ID, or null. |
| `StorageBytes` (init) | `long?` | The bytes stored, or null. |

#### `HotkeyUsagePage`

`Klyroo.Hotkey` · record

One page of usage metrics, returned by `HotkeyClient.GetUsageAsync`.

| Constructor | Description |
| :--- | :--- |
| `HotkeyUsagePage(IReadOnlyList<HotkeyUsage> Data, bool HasMore, string? NextCursor, JsonElement Total, DateTimeOffset From, DateTimeOffset To)` | One page of usage metrics, returned by `HotkeyClient.GetUsageAsync`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Data` (init) | `IReadOnlyList<HotkeyUsage>` | The usage rows of this page. |
| `From` (init) | `DateTimeOffset` | The start of the period. |
| `HasMore` (init) | `bool` | Whether more rows follow this page. |
| `NextCursor` (init) | `string?` | The cursor to pass as `after` to read the next page, or null. |
| `To` (init) | `DateTimeOffset` | The end of the period. |
| `Total` (init) | `JsonElement` | The totals, as the raw JSON Hotkey returns. |

#### `HotkeyWorkspace`

`Klyroo.Hotkey` · record

A Hotkey workspace and its settings.

| Constructor | Description |
| :--- | :--- |
| `HotkeyWorkspace(string Id, string Name, bool Personal, string Role, bool PhoneAlerts, IReadOnlyList<string>? EmbedOrigins, JsonElement Plan)` | A Hotkey workspace and its settings. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `EmbedOrigins` (init) | `IReadOnlyList<string>?` | The origins allowed to embed a live view, or null. |
| `Id` (init) | `string` | The workspace ID. |
| `Name` (init) | `string` | The workspace name. |
| `Personal` (init) | `bool` | Whether it is a personal workspace. |
| `PhoneAlerts` (init) | `bool` | Whether phone alerts are on. |
| `Plan` (init) | `JsonElement` | The plan, as the raw JSON Hotkey returns. |
| `Role` (init) | `string` | The `role` value Hotkey returns for the workspace. |

#### `WebhookEndpointSettings`

`Klyroo.Hotkey` · record

The webhook endpoint to create or change. A null value is left out of the request.

| Constructor | Description |
| :--- | :--- |
| `WebhookEndpointSettings(Uri? Url = null, IReadOnlyList<string>? Events = null, string? Description = null)` | The webhook endpoint to create or change. A null value is left out of the request. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Description` (init) | `string?` | A description of the endpoint. |
| `Events` (init) | `IReadOnlyList<string>?` | The event types to send, such as `"ask.done"`. At least one is required to create an endpoint. |
| `Url` (init) | `Uri?` | The HTTPS address that receives deliveries, without credentials or fragment. Required to create an endpoint. |

#### `WorkspaceUpdate`

`Klyroo.Hotkey` · record

The workspace settings to change with `HotkeyClient.UpdateWorkspaceAsync`. A null value is left out of the request.

| Constructor | Description |
| :--- | :--- |
| `WorkspaceUpdate(bool? PhoneAlerts = null, IReadOnlyList<string>? EmbedOrigins = null)` | The workspace settings to change with `HotkeyClient.UpdateWorkspaceAsync`. A null value is left out of the request. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `EmbedOrigins` (init) | `IReadOnlyList<string>?` | The origins allowed to embed a live view, such as `https://app.example.com`. |
| `PhoneAlerts` (init) | `bool?` | Turns phone alerts on or off. |

### Interfaces

#### `IHotkeyClient`

`Klyroo.Hotkey` · interface

The operations of `HotkeyClient`, to depend on in your services and to replace in their tests.

| Method | Returns | Description |
| :--- | :--- | :--- |
| `CancelAskAsync(string askId, string? note = null, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyAsk>` | Cancels an open ask (`POST /v1/asks/{id}/cancel`). |
| `CopyDownloadToAsync(string downloadId, Stream destination, CancellationToken cancellationToken = default)` | `Task` | Copies the content of a download into `destination` (`GET /v1/downloads/{id}/content`). |
| `CopyUsageCsvToAsync(Stream destination, DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, CancellationToken cancellationToken = default)` | `Task` | Copies usage metrics as CSV into `destination` (`GET /v1/usage` with `Accept: text/csv`). |
| `CreateAskAsync(AskCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyAsk>` | Asks a person to take over a browser, on one open tab or at one URL (`POST /v1/asks`). |
| `CreateBrowserAgentKeyAsync(string browserId, string name, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyAgentKey>` | Creates an API key scoped to one browser (`POST /v1/agent_keys`). |
| `CreateBrowserAsync(BrowserCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Creates a cloud browser (`POST /v1/browsers`). |
| `CreateEmbedAsync(string browserId, EmbedCreate settings, CancellationToken cancellationToken = default)` | `Task<HotkeyEmbed>` | Creates a short-lived live view of a browser, read-only or interactive (`POST /v1/browsers/{id}/embed`). |
| `CreateWebhookEndpointAsync(WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyWebhookEndpoint>` | Registers a webhook endpoint (`POST /v1/webhook_endpoints`). |
| `DeleteBrowserAsync(string browserId, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowserDeletion>` | Deletes a browser (`DELETE /v1/browsers/{id}`). |
| `DeleteDownloadAsync(string downloadId, CancellationToken cancellationToken = default)` | `Task` | Deletes a stored download (`DELETE /v1/downloads/{id}`). |
| `DeleteWebhookEndpointAsync(string endpointId, CancellationToken cancellationToken = default)` | `Task` | Deletes a webhook endpoint (`DELETE /v1/webhook_endpoints/{id}`). |
| `DownloadToFileAsync(string downloadId, string path, bool overwrite = false, CancellationToken cancellationToken = default)` | `Task` | Saves the content of a download as a file that is complete or absent, never half written (`GET /v1/downloads/{id}/content`). |
| `EnumerateAgentKeysAsync(string? browserId = null, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyAgentKey>` | Reads every agent key that matches, one page of 100 at a time (`GET /v1/agent_keys`). |
| `EnumerateAsksAsync(string? browserId = null, string? status = null, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyAsk>` | Reads every ask that matches, one page of 100 at a time (`GET /v1/asks`). |
| `EnumerateBrowsersAsync(BrowserFilter? filter = null, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyBrowser>` | Reads every browser that matches `filter`, one page of 100 at a time (`GET /v1/browsers`). |
| `EnumerateDownloadsAsync(string browserId, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyDownload>` | Reads every file downloaded in a browser, one page of 100 at a time (`GET /v1/browsers/{id}/downloads`). |
| `EnumerateEmbedsAsync(string browserId, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyEmbed>` | Reads every embed of a browser, one page of 100 at a time (`GET /v1/browsers/{id}/embeds`). |
| `EnumerateEventsAsync(string? browserId = null, string? type = null, string? after = null, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyEvent>` | Reads every event that matches, up to the last one so far, one page of 100 at a time (`GET /v1/events`). |
| `EnumerateSignInsAsync(string browserId, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeySignIn>` | Reads every sign-in saved in a browser, one page of 100 at a time (`GET /v1/browsers/{id}/sign_ins`). |
| `EnumerateTabsAsync(string browserId, CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyTab>` | Reads every tab open in a browser, one page of 100 at a time (`GET /v1/browsers/{id}/tabs`). |
| `EnumerateWebhookEndpointsAsync(CancellationToken cancellationToken = default)` | `IAsyncEnumerable<HotkeyWebhookEndpoint>` | Reads every webhook endpoint, one page of 100 at a time (`GET /v1/webhook_endpoints`). |
| `ExportUsageCsvToFileAsync(string path, DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, bool overwrite = false, CancellationToken cancellationToken = default)` | `Task` | Saves usage metrics as a CSV file that is complete or absent, never half written (`GET /v1/usage` with `Accept: text/csv`). |
| `ForgetSignInAsync(string browserId, string signInId, CancellationToken cancellationToken = default)` | `Task` | Removes a saved sign-in from a browser (`DELETE /v1/browsers/{id}/sign_ins/{signInId}`). |
| `GetAccountAsync(CancellationToken cancellationToken = default)` | `Task<HotkeyAccount>` | Reads the account that owns the API key, with its workspace (`GET /v1/account`). |
| `GetAskAsync(string askId, CancellationToken cancellationToken = default)` | `Task<HotkeyAsk>` | Reads one ask (`GET /v1/asks/{id}`). |
| `GetBrowserAsync(string browserId, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Reads one browser (`GET /v1/browsers/{id}`). |
| `GetDownloadAsync(string downloadId, CancellationToken cancellationToken = default)` | `Task<HotkeyDownload>` | Reads the metadata of one download (`GET /v1/downloads/{id}`). |
| `GetEmbedAsync(string embedId, CancellationToken cancellationToken = default)` | `Task<HotkeyEmbed>` | Reads one embed (`GET /v1/embeds/{id}`). |
| `GetOrCreateBrowserAsync(BrowserCreate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Creates a browser for `BrowserCreate.ExternalId`, or returns the one that already exists for it. |
| `GetUsageAsync(DateOnly? from = null, DateOnly? to = null, string? browserId = null, string? externalId = null, bool groupByExternalId = false, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyUsagePage>` | Reads one page of usage metrics (`GET /v1/usage`). |
| `GetWebhookEndpointAsync(string endpointId, CancellationToken cancellationToken = default)` | `Task<HotkeyWebhookEndpoint>` | Reads one webhook endpoint (`GET /v1/webhook_endpoints/{id}`). |
| `GetWorkspaceAsync(CancellationToken cancellationToken = default)` | `Task<HotkeyWorkspace>` | Reads the workspace settings, plan and allowed embed origins (`GET /v1/workspace`). |
| `ListAgentKeysAsync(string? browserId = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyAgentKey>>` | Reads one page of agent keys (`GET /v1/agent_keys`). |
| `ListAsksAsync(string? browserId = null, string? status = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyAsk>>` | Reads one page of asks (`GET /v1/asks`). |
| `ListBrowsersAsync(BrowserFilter? filter = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyBrowser>>` | Reads one page of browsers (`GET /v1/browsers`). |
| `ListDownloadsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyDownload>>` | Reads one page of the files downloaded in a browser (`GET /v1/browsers/{id}/downloads`). |
| `ListEmbedsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyEmbed>>` | Reads one page of the embeds of a browser (`GET /v1/browsers/{id}/embeds`). |
| `ListEventsAsync(string? browserId = null, string? type = null, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyEvent>>` | Reads one page of events (`GET /v1/events`). |
| `ListSignInsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeySignIn>>` | Reads one page of the sign-ins saved in a browser (`GET /v1/browsers/{id}/sign_ins`). |
| `ListTabsAsync(string browserId, int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyTab>>` | Reads one page of the tabs open in a browser (`GET /v1/browsers/{id}/tabs`). |
| `ListWebhookEndpointsAsync(int? limit = null, string? after = null, CancellationToken cancellationToken = default)` | `Task<HotkeyPage<HotkeyWebhookEndpoint>>` | Reads one page of webhook endpoints (`GET /v1/webhook_endpoints`). |
| `OpenDownloadStreamAsync(string downloadId, CancellationToken cancellationToken = default)` | `Task<HotkeyDownloadStream>` | Opens a download to read it as it arrives, with its metadata (`GET /v1/downloads/{id}`, then `GET /v1/downloads/{id}/content`). |
| `RenewAskLinkAsync(string askId, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyAsk>` | Issues a new handoff link for an ask (`POST /v1/asks/{id}/link`). The previous link stops working. |
| `RevokeAgentKeyAsync(string keyId, CancellationToken cancellationToken = default)` | `Task` | Revokes an agent key (`DELETE /v1/agent_keys/{id}`). |
| `RevokeEmbedAsync(string embedId, CancellationToken cancellationToken = default)` | `Task` | Revokes an embed (`DELETE /v1/embeds/{id}`). |
| `SleepBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Puts a browser to sleep (`POST /v1/browsers/{id}/sleep`). |
| `UpdateBrowserAsync(string browserId, BrowserUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Updates the name, external ID, time zone, languages or metadata of a browser (`PATCH /v1/browsers/{id}`). |
| `UpdateWebhookEndpointAsync(string endpointId, WebhookEndpointSettings settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyWebhookEndpoint>` | Updates the URL, event types or description of a webhook endpoint (`PATCH /v1/webhook_endpoints/{id}`). |
| `UpdateWorkspaceAsync(WorkspaceUpdate settings, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyWorkspace>` | Updates the workspace settings, such as phone alerts and embed origins (`PATCH /v1/workspace`). |
| `WaitForAskAsync(string askId, TimeSpan? pollInterval = null, CancellationToken cancellationToken = default)` | `Task<HotkeyAsk>` | Reads an ask again and again until it ends, and returns it (`GET /v1/asks/{id}`). |
| `WakeBrowserAsync(string browserId, string? idempotencyKey = null, CancellationToken cancellationToken = default)` | `Task<HotkeyBrowser>` | Wakes a sleeping browser (`POST /v1/browsers/{id}/wake`). |

### Enums

#### `HotkeyWebhookFailure`

`Klyroo.Hotkey` · enum

Why a webhook delivery was refused by `HotkeyWebhook.TryVerifyAndRead`.

| Value | Description |
| :--- | :--- |
| `None` | The delivery is authentic: nothing failed. |
| `MissingSignature` | The `Hotkey-Signature` header is missing or blank. |
| `MalformedSignature` | The header is not a timestamp followed by one to eight `v1` signatures. |
| `TimestampOutsideWindow` | The timestamp is more than 5 minutes away from the current time: an old delivery sent again, or a clock that is wrong. |
| `SignatureMismatch` | No signature matches: the secret is not the one of the endpoint, or the body is not the exact bytes that were signed. |
| `InvalidEvent` | The signature is right, but the body is not an event with an ID and a type. |
