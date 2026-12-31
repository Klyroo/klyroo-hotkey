# Concepts

How `Klyroo.Hotkey` separates server-side credentials from user sessions, models browser and handoff lifecycles, handles idempotency and retries, authenticates incoming webhooks with zero-allocation HMAC-SHA256 verification, and achieves NativeAOT compatibility.

## Server-side architecture and security boundary

Hotkey hosts persistent cloud browsers behind an HTTPS API (`https://console.hotkey.so/v1/`, or the `HotkeyClientOptions.BaseAddress` you set). Unlike the Blazor/MAUI UI libraries in Klyroo, `Klyroo.Hotkey` is strictly a **server-side** library because every operation requires secret credentials (a bearer API key or a webhook signing secret):

```text
  Blazor / MAUI client (authenticated user)
            |
            |  1. Authenticated call to your app API (no Hotkey key on client)
            v
  Your .NET backend  ----[2. HotkeyClient + Bearer key]---->  Hotkey HTTP API
            |                                                      |
            |  3. Return expiring ask.Link / embed.Url             |
            v     to authorized user only                          |
  User completes step in Hotkey hosted view                        |
            |                                                      |
            |<---------[4. POST raw body + Hotkey-Signature]-------+
            |
            +-- 5. HotkeyWebhook.VerifyAndRead (HMAC-SHA256, ±300s)
            +-- 6. Deduplicate on delivery.Id, verify browser ownership, resume workflow
```

Three invariants protect this boundary:

1. **Ownership lives in your database.** Your backend authenticates the user and maps their stable user ID (`ExternalId`) to `HotkeyBrowser.Id`. Never trust a browser ID sent by a client without checking your ownership table.
2. **Credentials never cross to the client.** Workspace API keys, browser-scoped keys and webhook secrets stay in server configuration (`IConfiguration`, environment variables, secret stores).
3. **Clients only receive scoped, expiring URLs.** `CreateAskAsync` returns a one-time expiring handoff link (`ask.Link`); `CreateEmbedAsync` returns a short-lived origin-restricted embed URL (`embed.Url`).

## Workspace keys vs browser-scoped keys

| Key type | Created by | Capabilities | Where it belongs |
| :--- | :--- | :--- | :--- |
| **Workspace key** | Hotkey console | Provision/delete browsers, configure workspace embed origins, manage webhook endpoints, read workspace usage | Provisioning service and admin backend only |
| **Browser-scoped agent key** | `CreateBrowserAgentKeyAsync` | Operates on a single browser only; revocable independently via `RevokeAgentKeyAsync` | Per-user background workers or isolated automation jobs |
| **Webhook signing secret** | `CreateWebhookEndpointAsync` / console | Authenticates incoming `POST` deliveries via `Hotkey-Signature` | Webhook receiver endpoint only |

Keeping the workspace key out of worker processes limits blast radius if a single job or worker is compromised.

## Idempotency and retry state machine

`HotkeyClient` serializes each JSON request body to UTF-8 bytes **once** before entering the retry loop, because Hotkey compares exact payload bytes when an `Idempotency-Key` is replayed.

The table shows the defaults. `HotkeyClientOptions` changes the number of retries and the longest delay, never which operations are retried.

| Operation class | Automatic retries | Retry triggers | Max delay waited |
| :--- | :--- | :--- | :--- |
| Safe reads (`GET`) | Up to 2 retries | `ConnectionError`, `ResponseEnded`, HTTP `429`, `500`, `502`, `503`, `504` | 30 seconds |
| Idempotent mutations (`POST`/`PATCH` with `idempotencyKey`, or auto-generated per-call GUID) | Up to 2 retries | Same as above + Hotkey error code `idempotency_key_in_use` | 30 seconds |
| `CreateEmbedAsync` | **0 retries** (sent once) | None — each call mints a fresh embed token | — |
| `DELETE` calls (`DeleteBrowserAsync`, `RevokeEmbedAsync`, `RevokeAgentKeyAsync`, etc.) | **0 retries** (sent once) | None | — |

- **Backoff calculation:** `HotkeyClient` respects the HTTP `Retry-After` header (delta or date) first, then the JSON error's `retry_after` field, and waits exactly that long. Without either, the delay doubles at each attempt (`1s`, `2s`, then `4s` and so on if you raise `MaxRetries`; `250ms`, `500ms` for connection drops), and the client waits a random 50 to 100 percent of it, so that workers that failed together do not come back together.
- **30-second ceiling:** If Hotkey asks to wait longer than `MaxRetryDelay` (30 seconds by default), `HotkeyClient` throws `HotkeyException` immediately with `RetryAfter` populated so your web request thread is never stalled and a durable queue can reschedule the job.
- **Conflict recovery (`GetOrCreateBrowserAsync`):** Catches `409 Conflict` when `Code == "browser_exists"` and `ExistingBrowserId` is present, fetches that browser, and confirms `existing.ExternalId == settings.ExternalId` before returning it.

## Signed webhook verification

`HotkeyWebhook.VerifyAndRead` authenticates the raw HTTP body **before** deserializing JSON:

1. **Header validation:** Parses `Hotkey-Signature` strictly as `t=<unix_seconds>` followed by one to eight `,v1=<64_hex_chars>` entries (rejecting any other entry, malformed hex, overlong timestamps, or a ninth signature).
2. **Replay window:** Rejects timestamps outside **±300 seconds (5 minutes)** around `now ?? DateTimeOffset.UtcNow`.
3. **Constant-time HMAC-SHA256:** Hashes `"<timestamp>." + rawBody` using stack-allocated buffers for the timestamp prefix and standard-length secrets, zeroes secret bytes in a `finally` block (`CryptographicOperations.ZeroMemory`), and compares it against every `v1` entry with `CryptographicOperations.FixedTimeEquals`. One match is enough. With several secrets (the `IReadOnlyList<string>` overload), it computes one digest per secret and accepts the delivery if any digest matches any entry.
4. **Source-generated deserialization:** Deserializes `HotkeyEvent` with `HotkeyJsonContext.Default.HotkeyEvent` only after authentication succeeds, and rejects events missing a non-empty `Id` or `Type`.

The `ReadOnlySequence<byte>` and `Stream` overloads make the same checks. `TryVerifyAndRead` also says which one failed.

Because verification hashes the exact transmitted bytes, parsing and re-serializing JSON before calling `VerifyAndRead` will break the signature.

## Transport hardening and credential hygiene

- **Header injection protection:** Both `apiKey` and caller-supplied `idempotencyKey` are validated to reject whitespace, ASCII control characters (`\r`, `\n`, `< 0x21`, `0x7f`) and any character outside ASCII.
- **No key over plain HTTP:** `BaseAddress` must use HTTPS. HTTP is accepted for this machine only, or with `AllowInsecureBaseAddress = true`. The address is checked once, when the client is created, and copied.
- **Resource ID validation:** Every resource identifier (`browserId`, `askId`, `embedId`, `downloadId`, `keyId`, `endpointId`, `signInId`) is validated to contain only ASCII letters, digits, `_` and `-` before building request paths, eliminating path traversal or query smuggling.
- **Bounded error responses:** Error bodies are read with a 64 KiB cap (`MaxErrorBodyBytes`) so a misbehaving proxy returning a large HTML page cannot exhaust backend memory.
- **Bounded JSON responses:** Successful JSON bodies are read up to `HotkeyClient.MaxResponseBytes` (16 MiB by default). The client checks `Content-Length` before reading, and counts the bytes as it reads a chunked or decompressed body. A larger body throws `InvalidDataException`. Downloads and CSV exports are streamed and are not limited.
- **Whole files only:** `DownloadToFileAsync` and `ExportUsageCsvToFileAsync` write a temporary file in the folder of the destination and move it into place once it is on the disk. A body shorter than its `Content-Length` is an error for every download, even when the HTTP handler does not report it.
- **No redirects or cookies:** `AddKlyrooHotkey` configures `SocketsHttpHandler` with `AllowAutoRedirect = false` (preventing bearer token leakage to a redirect target), `UseCookies = false`, `PooledConnectionLifetime = 2 minutes` (safe DNS rotation), `ConnectTimeout = 10 seconds` and `MaxResponseHeadersLength = 32` KiB.
- **Secret-safe models:** Types carrying expiring links, embed tokens or secrets (`HotkeyAsk`, `HotkeyEmbed`, `HotkeyAgentKey`, `HotkeyWebhookEndpoint`) are `sealed class` types rather than `record` types, so compiler-generated `ToString()` never prints sensitive fields into structured logs.
- **Telemetry without content:** The traces, metrics and logs of the client (`HotkeyDiagnostics`) name operations, statuses and error codes. They hold no key, link, identifier, address, body or exception message, and an error code or request ID that does not look like one is dropped. A test runs the operations with a marked value in every argument and answer and checks that none is recorded.

## Source-generated JSON and NativeAOT

All request and response types are serialized through a compile-time `System.Text.Json` `JsonSerializerContext` (`HotkeyJsonContext`, public so that you can store or send the models the same way) with `snake_case` naming and null omission. `Klyroo.Hotkey` uses zero runtime reflection and builds cleanly under `IsTrimmable = true` and `IsAotCompatible = true`.

## Design decisions and trade-offs

- **Server-side only, outside `Klyroo.Stack`.** Keeping `Klyroo.Hotkey` as an independently versioned server-side package avoids pulling API-credential workflows into browser or mobile clients and adds zero overhead to apps that do not need cloud browsers. The cost is one extra package reference and registration call when you adopt it.
- **Sealed classes for secret-bearing payloads.** Avoiding `record` on `HotkeyAsk`, `HotkeyEmbed`, `HotkeyAgentKey` and `HotkeyWebhookEndpoint` prevents accidental secret disclosure in logs. The trade-off is no compiler-synthesized value equality on those four types.
- **Bounded retries with a 30-second ceiling by default.** Retrying up to twice for short delays absorbs brief transient faults without tying up ASP.NET Core request threads on long rate limits.
- **No automatic retry on `CreateEmbedAsync`.** Minting an embed creates a new token per request, so blind retries could issue untracked live-view tokens.
- **Raw-byte HMAC verification before JSON parsing.** Hashing the exact HTTP body bytes avoids JSON canonicalization mismatches and blocks unauthenticated payloads before deserialization. The trade-off is that the whole body is in memory before it is parsed: `VerifyAndReadAsync` limits it to 1 MiB by default.
