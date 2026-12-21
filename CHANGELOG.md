# Changelog

All notable changes to `Klyroo.Hotkey` are documented in this file.

## [Unreleased]

### Added

- `HotkeyWebhook.VerifyAndRead(ReadOnlySpan<byte>, string?, IReadOnlyList<string> secrets, DateTimeOffset?)` accepts a delivery signed with any of several secrets, so a receiver can accept the old and the new secret while it rotates them.

### Changed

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
