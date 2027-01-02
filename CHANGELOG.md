# Changelog

All notable changes to `Klyroo.Hotkey` are documented in this file.

## [Unreleased]

## [0.2.0-preview.1]

### Added

- Guides to check the account behind a key and to read a list page by page, and a place in a guide for every public type.
- `examples/HandoffExample`, a program that shows one browser per user, a handoff, its signed webhook and a long rate limit, against simulated answers: no account and no key. CI publishes it with NativeAOT, with the whole library, and runs it.
- `HotkeyClient.DownloadToFileAsync` and `HotkeyClient.ExportUsageCsvToFileAsync` write a file that is complete or absent: the content goes to a temporary file in the same folder, then is moved into place in one step.
- `HotkeyClient.OpenDownloadStreamAsync` returns a `HotkeyDownloadStream`, a stream over the response with the metadata of the download.
- `HotkeyClientOptions`, for a new constructor of `HotkeyClient` and a new overload of `AddKlyrooHotkey`: the address of the API, the number of retries and their longest delay, the clock, and the size limit of an answer. An `http://` address of another machine is refused unless `AllowInsecureBaseAddress` is true, because it would expose the API key.
- `IHotkeyClient`, with every operation of `HotkeyClient`. `AddKlyrooHotkey` registers it, unless the collection already has one.
- `HotkeyDiagnostics` names an `ActivitySource` and a `Meter`: one activity per operation, its duration and its retries. The client also logs retries, failures and, at the debug level, successes. None of them holds a key, a link, an identifier or content, and nothing is recorded when nobody listens. The package now references `Microsoft.Extensions.Logging.Abstractions` directly; `Microsoft.Extensions.Http` already brought it.
- `EnumerateTabsAsync`, `EnumerateAsksAsync`, `EnumerateSignInsAsync`, `EnumerateEmbedsAsync`, `EnumerateDownloadsAsync`, `EnumerateEventsAsync`, `EnumerateAgentKeysAsync` and `EnumerateWebhookEndpointsAsync` read a list to its end. `EnumerateEventsAsync` can start after the last event you handled.
- `HotkeyClient.WaitForAskAsync` reads an ask until it ends.
- `HotkeyWebhook.TryVerifyAndRead` says why a delivery is refused, as a `HotkeyWebhookFailure`. `VerifyAndRead` and `TryVerifyAndRead` accept a `ReadOnlySequence<byte>`, and `VerifyAndReadAsync` reads the request stream itself, up to a maximum size.
- `HotkeyJsonContext` is public, to store or send the models without reflection.

### Changed

- When Hotkey gives no `Retry-After`, the client waits a random 50 to 100 percent of its delay (1 then 2 seconds, or 250 then 500 milliseconds after a lost connection), so that clients that failed together do not retry together.
- A failed or cancelled `CopyDownloadToAsync` or `CopyUsageCsvToAsync` gives a stream that can seek the length and the position it had before the copy. It used to keep partial bytes.
- A download or CSV export that ends before its `Content-Length` throws, whatever the HTTP handler. `SocketsHttpHandler` already did.

## [0.1.0-preview.4]

### Changed

- The getting started guide can be followed as written: one `Program.cs` with the endpoints in extension methods, and the interfaces they use with an in-memory implementation.

## [0.1.0-preview.3]

### Added

- XML documentation for every public type and member: the route each `HotkeyClient` method calls, its parameters, the exceptions it throws and whether it is retried. The build now fails on an undocumented public member (`CS1591` is no longer suppressed).
- `HotkeyClient.MaxResponseBytes` (default 16 MiB) limits the size of a successful JSON response. A larger body throws `InvalidDataException`, whether the size comes from `Content-Length` or from counting a chunked or decompressed body. Downloads and CSV exports are not limited.
- `HotkeyWebhook.VerifyAndRead(ReadOnlySpan<byte>, string?, IReadOnlyList<string> secrets, DateTimeOffset?)` accepts a delivery signed with any of several secrets, so a receiver can accept the old and the new secret while it rotates them.

### Changed

- A successful JSON response larger than 16 MiB now throws `InvalidDataException` instead of being read whole. Raise `HotkeyClient.MaxResponseBytes` if you expect larger pages.
- `HotkeyWebhook.VerifyAndRead` accepts a `Hotkey-Signature` header with up to eight `v1` signatures and succeeds if any of them matches. It used to accept exactly one. A header with more than eight, or with any malformed entry, is still rejected.

### Fixed

- `HotkeyClient` rejects an API key or idempotency key that is not printable ASCII (an accented letter, a Unicode line separator) with an `ArgumentException` when it is given, instead of an `HttpRequestException` when the request is sent.

## [0.1.0-preview.2]

### Changed

- Verified NuGet package icon (`hotkey.png`) and `.NET 10` + `.NET 11` multi-targeting (`net10.0;net11.0`).

## [0.1.0-preview.1]

### Added
- NativeAOT-compatible server-side `.NET 11` client (`HotkeyClient`) for Hotkey cloud browsers, profiles, files, downloads, embeds, and sessions.
- Hardened `AddKlyrooHotkey(...)` DI registration with `SocketsHttpHandler` (`AllowAutoRedirect = false`, `UseCookies = false`, `DecompressionMethods.All` including `.NET 11` Zstandard).
- Zero-allocation constant-time HMAC-SHA256 webhook verifier (`HotkeyWebhook.VerifyAndRead`) with ±5 minute replay protection and key zeroization.
- Complete Diátaxis documentation suite, interactive playground in `klyroo-stack`, and AI agent skill.
