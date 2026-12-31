---
name: klyroo-hotkey
description: Server-side .NET 11 NativeAOT client for Hotkey cloud browser management, human-in-the-loop handoffs, and HMAC-SHA256 webhooks.
---

# Klyroo.Hotkey Skill

Use `Klyroo.Hotkey` whenever a .NET 11 backend, worker, or ASP.NET Core / Blazor Server app needs to provision and control cloud browsers, generate short-lived embed URLs for human handoff, or verify Hotkey webhooks.

## Package & Registration

- **Package**: `Klyroo.Hotkey` (server-side only; never ship API keys in Blazor WebAssembly or MAUI client bundles).
- **DI registration**:
  ```csharp
  builder.Services.AddKlyrooHotkey(sp =>
      sp.GetRequiredService<IConfiguration>()["Hotkey:ApiKey"]!);
  ```
  `AddKlyrooHotkey` configures a hardened `SocketsHttpHandler` (`AllowAutoRedirect = false`, `UseCookies = false`, `AutomaticDecompression = DecompressionMethods.All` including `.NET 11` Zstandard).

  To change the settings, pass a second function: `AddKlyrooHotkey(getApiKey, (sp, options) => options.MaxRetries = 4)`. `HotkeyClientOptions` has `BaseAddress` (HTTPS, or HTTP on this machine only), `AllowInsecureBaseAddress`, `MaxRetries`, `MaxRetryDelay`, `MaxResponseBytes` and `TimeProvider`.
- **Interface**: inject `IHotkeyClient` in services that need a test double. It has every operation of `HotkeyClient`.

## Core APIs

- **`HotkeyClient`**:
  - `GetOrCreateBrowserAsync(new BrowserCreate(ExternalId: userId, ...))` — idempotent provisioning; verifies returned `ExternalId` on `409 browser_exists`.
  - `CreateEmbedAsync(browserId, new EmbedCreate(...))` — non-retried, short-lived handoff URL for human intervention (MFA, CAPTCHA, login).
  - `EnumerateBrowsersAsync(new BrowserFilter(...))` — cursor-paginated `IAsyncEnumerable<HotkeyBrowser>`. Tabs, asks, sign-ins, embeds, downloads, events, agent keys and webhook endpoints have an `Enumerate...Async` too.
  - `WaitForAskAsync(askId)` — polls until the ask ends. For tools and tests; a server uses the webhook.
  - `DownloadToFileAsync(downloadId, path, overwrite)` and `ExportUsageCsvToFileAsync(path, ...)` — write a file that is complete or absent (temporary file, then an atomic move). Prefer them to `CopyDownloadToAsync` with a `FileStream`.
  - `OpenDownloadStreamAsync(downloadId)` — returns a `HotkeyDownloadStream` with the metadata in `Download`. Dispose it.
  - `CopyDownloadToAsync(downloadId, destination)` — streams into your own stream; a failed copy is undone if the stream can seek.
- **`HotkeyWebhook.VerifyAndRead(rawBody, signature, secret)`**:
  - Constant-time HMAC-SHA256 verification over `"{timestamp}.{rawBody}"`, ±300 s replay window, stack-allocated key zeroization, source-generated JSON deserialization (`HotkeyJsonContext`).
  - Accepts the delivery when any `v1` signature of the header matches (at most eight are read). Pass `IReadOnlyList<string> secrets` instead of one secret to accept the old and the new secret during a rotation.
  - `TryVerifyAndRead(..., out delivery, out failure)` also gives a `HotkeyWebhookFailure` to log. `VerifyAndReadAsync(stream, ...)` reads the request body itself, up to `maxBodyBytes`.
  - Always deduplicate deliveries by the returned `HotkeyEvent.Id`.
- **`HotkeyJsonContext`**: public source-generated JSON context, to store or send the models with NativeAOT.
- **`HotkeyDiagnostics`**: `ActivitySourceName` and `MeterName` for OpenTelemetry (`AddSource`, `AddMeter`). The client also logs to `ILogger<HotkeyClient>`. No secret, identifier or content is recorded.

## Security Rules

- Keep `apiKey` and webhook `secret` strictly server-side.
- Pass the **exact raw request bytes** (before JSON deserialization) to `HotkeyWebhook.VerifyAndRead`.
- Never retry `CreateEmbedAsync` blindly without checking `HotkeyException.RetryAfter`.
