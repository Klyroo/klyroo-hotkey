# Concepts

How `Klyroo.Hotkey` separates server-side credentials from user sessions, handles retries and idempotency, and authenticates incoming webhook deliveries.

## Server-side architecture

Hotkey manages cloud browsers behind an HTTP API (`https://console.hotkey.so/v1/`). `Klyroo.Hotkey` is intentionally a **server-side** .NET client:

```text
  Blazor / MAUI client (authenticated user)
            |
            |  your application API
            v
  Your .NET backend  ----[HotkeyClient + API key]---->  Hotkey HTTP API
            ^                                                 |
            |--------[Hotkey-Signature + raw body]------------|
                      HotkeyWebhook.VerifyAndRead
```

1. **Ownership lives in your backend.** Your application authenticates the user and maps their stable user ID (`ExternalId`) to a Hotkey browser ID (`HotkeyBrowser.Id`). Never trust a browser ID supplied directly by a client without checking your mapping.
2. **Secrets stay on the server.** Workspace keys, browser-scoped keys and webhook secrets never reach WebAssembly or a mobile app.
3. **Clients receive only scoped, expiring URLs.** When a human step or live view is needed, your backend calls `CreateAskAsync` or `CreateEmbedAsync` and returns only the expiring link or embed URL to the authorized user.

## Workspace keys vs browser-scoped keys

A workspace key can provision browsers, configure workspace embed origins and manage webhook endpoints. Once a browser exists for a user, you can issue a browser-scoped key with `CreateBrowserAgentKeyAsync` so user-specific background workers only have access to that single browser.

## Idempotency and retries

`HotkeyClient` serializes request bodies to UTF-8 bytes once before entering the retry loop, because Hotkey compares exact payload bytes when an `Idempotency-Key` is replayed.

- **Safe reads (`GET`)** and **idempotent mutations** (methods accepting an `idempotencyKey`; if omitted, `HotkeyClient` generates a per-call key) are retried up to **2 times** on connection failures, `429`, `500`, `502`, `503`, `504` and `idempotency_key_in_use`.
- **Retry delays** honor the `Retry-After` HTTP header or the JSON error's `retry_after` field, falling back to linear backoff (`1s`, `2s`). Any delay longer than **30 seconds** is not waited on; instead `HotkeyException` is thrown with `RetryAfter` populated so your caller or job queue can reschedule.
- **Embed creation (`CreateEmbedAsync`) and `DELETE` calls** are sent once without automatic retry (`CreateEmbedAsync` mints a new token on every call).
- **Provisioning conflicts (`GetOrCreateBrowserAsync`)** catch `409 Conflict` with `Code == "browser_exists"` and `ExistingBrowserId`, fetch that browser and verify that `existing.ExternalId == settings.ExternalId` before returning it.

## Signed webhook verification

`HotkeyWebhook.VerifyAndRead` authenticates the raw HTTP body **before** deserializing JSON:

1. Parses the `Hotkey-Signature` header (`t=<unix_seconds>,v1=<64_hex_chars>`).
2. Rejects timestamps outside a **±300 second (5-minute)** window around `now ?? DateTimeOffset.UtcNow`.
3. Computes `HMAC-SHA256(secret, "<timestamp>." + rawBody)` and compares it to `v1` using `CryptographicOperations.FixedTimeEquals`.
4. Deserializes `HotkeyEvent` with snake_case JSON naming and requires non-empty `Id` and `Type`.

Because verification hashes the exact transmitted bytes, re-serializing a parsed JSON object will break the signature. Always pass the raw request body bytes.

## Credential and link hygiene

Types that carry one-time links, embed tokens or secrets (`HotkeyAsk`, `HotkeyEmbed`, `HotkeyAgentKey`, `HotkeyWebhookEndpoint`) are sealed classes rather than C# `record` types. That prevents compiler-generated `ToString()` implementations from accidentally printing sensitive links or tokens into structured logs.

`AddKlyrooHotkey` also disables `AllowAutoRedirect` and `UseCookies` on the underlying `HttpClientHandler` so bearer tokens are never forwarded to a redirect target and no ambient cookie state leaks between requests.

## Design decisions and trade-offs

- **Server-side only, outside `Klyroo.Stack`.** Keeping `Klyroo.Hotkey` as an optional server-side package avoids shipping API credential workflows into browser or mobile clients and avoids adding HTTP dependencies to apps that do not need cloud browsers. The cost is one extra package reference and registration call when you adopt it.
- **Sealed classes for secret-bearing payloads.** Using sealed classes instead of `record` types for `HotkeyAsk`, `HotkeyEmbed`, `HotkeyAgentKey` and `HotkeyWebhookEndpoint` stops default `ToString()` formatting from leaking expiring links or tokens into structured logs. The cost is losing compiler-synthesized value equality on those four types.
- **Bounded retries with a 30-second ceiling.** Retrying up to twice for delays of 30 seconds or less absorbs brief transient faults without stalling HTTP request threads on long rate limits. Delays over 30 seconds throw `HotkeyException` with `RetryAfter` so a background queue can reschedule cleanly.
- **No automatic retry on `CreateEmbedAsync`.** Minting an embed creates a new token per request, so blind retries could issue untracked live-view tokens. Callers explicitly decide when to mint another embed.
- **Raw-byte HMAC verification before JSON parsing.** Hashing the exact HTTP body bytes avoids canonicalization bugs and blocks unauthenticated payloads before deserialization. The cost is that ASP.NET Core handlers must buffer the raw body stream before reading JSON.
