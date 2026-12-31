# Klyroo.Hotkey

A server-side .NET 10 and .NET 11 client for [Hotkey](https://docs.hotkey.so/). Add it to a .NET backend to keep one cloud browser per user, request a human handoff and handle the events that follow.

[![CI](https://github.com/klyroo/klyroo-hotkey/actions/workflows/ci.yml/badge.svg)](https://github.com/klyroo/klyroo-hotkey/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/Klyroo.Hotkey.svg)](https://www.nuget.org/packages/Klyroo.Hotkey)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/klyroo/klyroo-hotkey/blob/main/LICENSE) [![Docs](https://img.shields.io/badge/docs-hotkey.klyroo.xyz-c85b37)](https://hotkey.klyroo.xyz/) [![Discord](https://img.shields.io/badge/discord-join%20the%20community-5865F2?logo=discord&logoColor=white)](https://klyroo.xyz/discord/) [![Good first issues](https://img.shields.io/github/issues/Klyroo/klyroo-hotkey/good%20first%20issue?label=good%20first%20issues&color=7057ff)](https://github.com/Klyroo/klyroo-hotkey/issues?q=is%3Aopen+label%3A%22good+first+issue%22)

[![The Klyroo.Hotkey playground: a provisioned browser profile with a waiting human handoff and its expiring link, the knobs on the left and the C# code on the right](https://raw.githubusercontent.com/Klyroo/klyroo-hotkey/main/.github/assets/playground-light.png)](https://klyroo.xyz/playground/hotkey/)

**[Documentation](https://hotkey.klyroo.xyz/)** · **[Open the playground](https://klyroo.xyz/playground/hotkey/)** · [Getting started](docs/getting-started.md) · [Guides](docs/guides.md) · [Contributing](CONTRIBUTING.md) · **[Discord](https://klyroo.xyz/discord/)**

![Klyroo.Hotkey emblem](https://raw.githubusercontent.com/Klyroo/klyroo-hotkey/main/assets/hotkey.png)

## Why Klyroo.Hotkey

The Hotkey HTTP API is small, but calling it from a backend means getting retries, idempotency, webhook signatures and credential handling right on every call, and `HotkeyClient` and `HotkeyWebhook` take care of that part:

- **Provisioning survives retries and races.** `GetOrCreateBrowserAsync` keys a browser to your user ID (`ExternalId`), and on a `409 browser_exists` it fetches the existing browser and checks that its `ExternalId` matches before returning it, so two concurrent sign-ups get one browser and a conflict never links the wrong user.
- **Retries cannot apply a write twice.** Each request body is serialized once, and creates and updates carry an `Idempotency-Key` (yours, or one generated for the call), so a retried request replays the same bytes. Reads and those writes are retried, at most twice by default, on connection errors and on `429`, `500`, `502`, `503` and `504` answers; `Retry-After` delays up to 30 seconds are honored, other delays have a random part so that workers do not retry together, and a longer delay is returned in `HotkeyException.RetryAfter` for your job queue to reschedule.
- **Webhooks are checked before they are parsed.** `HotkeyWebhook.VerifyAndRead` computes HMAC-SHA256 over the raw bytes, compares it in constant time and rejects timestamps more than five minutes away, so a forged, altered or replayed delivery returns `null` and never reaches your JSON binder.
- **Inputs are validated before they become a URL or a header.** Resource IDs may only contain ASCII letters, digits, `_` and `-`, API keys and idempotency keys with whitespace, control characters or non-ASCII characters are refused, and ask and webhook URLs are checked for scheme and embedded credentials, so a value that came from a user cannot rewrite the request path or add a header.
- **Secrets stay out of your logs.** `HotkeyAsk`, `HotkeyEmbed`, `HotkeyAgentKey` and `HotkeyWebhookEndpoint` are classes rather than records, so their generated `ToString()` does not print the handoff link, the embed token or the key and endpoint secrets.
- **You can see what it does.** `HotkeyDiagnostics` names an `ActivitySource` and a `Meter` for the duration, the retries and the errors of each operation, and the client logs retries and failures. No key, link, identifier or content reaches them, and they cost nothing when nobody listens.
- **It publishes with NativeAOT.** Every contract goes through a source-generated `System.Text.Json` context, and CI builds the package with the AOT and trimming analyzers, so a worker or minimal API that uses it can be published with `PublishAot`.

The [playground](https://klyroo.xyz/playground/hotkey/) runs the real `HotkeyClient` and `HotkeyWebhook.VerifyAndRead` in your browser against an in-memory HTTP handler: provision a browser (with a simulated `409` conflict), create, renew or cancel a handoff, mint a live-view embed or a scoped key, and send tampered, stale or replayed webhook deliveries, while a wire trace lists each request and the C# beside it follows the knobs.

## What you can build

| You want | Start with |
| :--- | :--- |
| One persistent cloud browser per user, created once even under concurrent requests | [Provision and reuse one browser per user](docs/guides.md#provision-and-reuse-one-browser-per-user) |
| A sign-in, MFA or approval step that the user completes in their own browser session | [Request a human handoff, renew links and manage sign-ins](docs/guides.md#request-a-human-handoff-renew-links-and-manage-sign-ins) |
| A webhook endpoint that resumes a workflow exactly once per event | [Verify and deduplicate signed webhook deliveries](docs/guides.md#verify-and-deduplicate-signed-webhook-deliveries) |
| A read-only or interactive live view of the user's browser inside your web app | [Configure origins and embed a live view](docs/guides.md#configure-origins-and-embed-a-live-view) |
| A job that copies the PDFs and exports a browser downloaded into your own storage | [Stream browser downloads and usage exports](docs/guides.md#stream-browser-downloads-and-usage-exports) |
| A per-user worker that cannot reach any other user's browser | [Issue and revoke browser-scoped agent keys](docs/guides.md#issue-and-revoke-browser-scoped-agent-keys) |
| A Blazor or .NET MAUI page that shows the handoff link without holding the API key | [Call the endpoint from a Blazor or .NET MAUI client](docs/getting-started.md#5-call-the-endpoint-from-a-blazor-or-net-maui-client) |
| Traces, metrics and logs of the calls, without secrets | [Trace, measure and log the calls](docs/guides.md#trace-measure-and-log-the-calls) |
| Unit tests of your handoff and webhook flow with no network calls | [Test workflows without network calls](docs/guides.md#test-workflows-without-network-calls) |

## Features

- **Browser profiles**: provision a cloud browser per user and manage its lifecycle, locale and tabs.
- **Human handoffs**: give a user an expiring link to complete a sign-in or confirmation.
- **Live views**: display an authorized browser in an expiring read-only or interactive embed.
- **Signed events**: verify webhook payloads before resuming a workflow or processing a download.

## Packages

| Package | Description |
| :--- | :--- |
| `Klyroo.Hotkey` | Server-side .NET 10 and .NET 11 client (`HotkeyClient`, `IHotkeyClient`), DI registration (`AddKlyrooHotkey`), typed request/response models and HMAC-SHA256 webhook verifier (`HotkeyWebhook`). Depends on `Microsoft.Extensions.Http` and the logging abstractions it already brings. |

## Build and install

Add the package to your server project from NuGet. It is a prerelease, so the command needs `--prerelease`:

```bash
dotnet add package Klyroo.Hotkey --prerelease
```

To try a change of this repository in your app, build the package to a local folder and restore from it:

```bash
dotnet pack src/Klyroo.Hotkey -c Release -o artifacts
dotnet add /path/to/Server.csproj package Klyroo.Hotkey --version 0.1.0-preview.4 --no-restore
dotnet restore /path/to/Server.csproj --source "$PWD/artifacts" --source https://api.nuget.org/v3/index.json
```

## Add a browser and request a handoff

```csharp
using Klyroo.Hotkey;

// Configure this in the server project's Program.cs.
builder.Services.AddKlyrooHotkey(
    services => services.GetRequiredService<IConfiguration>()["Hotkey:ApiKey"]
        ?? throw new InvalidOperationException("Missing server setting Hotkey:ApiKey."));
```

Set `Hotkey__ApiKey` via the server's secret configuration. For every operation, resolve the Hotkey browser ID from your authenticated user's server-side mapping. Only the provisioning backend needs a workspace key. Use a key scoped to a single browser for that user's other operations.

```csharp
// In an authenticated handler after resolving userId on the server.
var browser = await hotkey.GetOrCreateBrowserAsync(
    new BrowserCreate(ExternalId: userId, TimeZone: "Europe/Paris", Languages: ["fr-FR"]),
    idempotencyKey: provisioningOperationId,
    cancellationToken: cancellationToken);

var ask = await hotkey.CreateAskAsync(
    new AskCreate(browser.Id, "Sign in to your reporting portal",
        Url: new Uri("https://reports.example.com/sign-in")),
    idempotencyKey: handoffOperationId,
    cancellationToken: cancellationToken);
```

Persist the operation IDs and use the same ID and request body if the caller retries. Keep hand links and live-view URLs private and deliver them only to the authorized user. An ask can optionally offer the user the choice to save their sign-in. The backend handles the resulting event or reads the ask status.

## API coverage

| Task | Client operations |
| --- | --- |
| Browsers | List, page, provision by external ID, update locale and metadata, wake, sleep, delete, and list tabs |
| Human handoffs | Create, find, wait for, cancel or renew an ask, list saved sign-in metadata and forget a saved sign-in |
| Live view | Configure workspace origins, create an expiring view or interactive embed, list, inspect and revoke embeds |
| Files | List browser downloads, including saved PDFs, save them to a file in one step, open or copy them as a stream, and delete them |
| Events and usage | Read the event cursor, query usage, stream its CSV export or save it to a file |
| Access and delivery | Read workspace and account, issue and revoke browser-scoped keys, manage webhook endpoints and verify deliveries |

Every list can be read page by page (`List...Async`) or to its end (`Enumerate...Async`).

Browser execution and session storage are provided by Hotkey. Site permissions, camera and microphone, passkeys, proxy routing and billing are managed through Hotkey itself. See the [HTTP API](https://docs.hotkey.so/api) and [embed documentation](https://docs.hotkey.so/embed).

## Receive webhooks

Pass the raw request bytes and the `Hotkey-Signature` header to `HotkeyWebhook.VerifyAndRead` before JSON parsing. Reject a null result, or call `TryVerifyAndRead` to log the reason. `VerifyAndReadAsync` takes the request stream directly. The verifier checks HMAC-SHA256 and a five-minute window, and accepts the delivery when any of the header's `v1` signatures matches. To rotate the secret, pass the old and the new secret together during the switch. Deduplicate using the authenticated event's `Id` in your durable queue or database, then return 2xx once you have recorded it. The API key and the endpoint's webhook secret are separate credentials. See the [delivery contract](https://docs.hotkey.so/webhooks).

By default, the client retries safe reads and supported idempotent writes a maximum of twice. It honors retry delays up to 30 seconds and returns longer delays in `HotkeyException.RetryAfter`. `HotkeyClientOptions` changes both limits, the [address of the API](docs/guides.md#change-the-address-the-retries-and-the-limits) and the clock. Embed creation is sent once because every call mints a new token. `DownloadToFileAsync` and `ExportUsageCsvToFileAsync` write a file that is complete or absent. Copies to a stream leave it open, and undo a failed copy if the stream can seek.

## Documentation

| | |
| :--- | :--- |
| [Getting started](docs/getting-started.md) | Step-by-step first integration |
| [Guides](docs/guides.md) | Task-oriented recipes for profiles, handoffs, webhooks, embeds and testing |
| [Concepts](docs/concepts.md) | Server-side ownership, scoped keys, retries and webhook verification |
| [Platforms](docs/platforms.md) | Server hosting, Blazor render modes, .NET MAUI clients and trimming |
| [API reference](docs/api-reference.md) | Every public type and member |
| [FAQ](docs/faq.md) | Troubleshooting and limitations |

## Compatibility

- .NET 10 and .NET 11: the package targets `net10.0` and `net11.0`, and building this repository needs the .NET 11 SDK (`global.json`).
- Server-side .NET library with no UI dependency (`Microsoft.Extensions.Http` and its logging abstractions only).
- Blazor Web (Static SSR, Interactive Server, WebAssembly, Auto) and .NET MAUI apps (Blazor Hybrid and Native) connect through your authenticated backend API so API keys and webhook secrets never reach the client.

## Klyroo ecosystem

Klyroo is a family of independent .NET libraries that compose. Each one has its own repository, versions and releases.

| Library | Description |
| :--- | :--- |
| [Klyroo.UI](https://github.com/klyroo/klyroo-ui) | Accessible Blazor components for the web and .NET MAUI Blazor Hybrid, styled with Tailwind CSS v4 |
| [Klyroo.Query](https://github.com/klyroo/klyroo-query) | Typed query model, URL state sync, and IQueryable / EF Core execution |
| [Klyroo.Table](https://github.com/klyroo/klyroo-table) | Data lists with table and card-grid layouts, filters, selection and actions |
| [Klyroo.Form](https://github.com/klyroo/klyroo-form) | Schema-driven forms, validation and wizards |
| [Klyroo.Dashboard](https://github.com/klyroo/klyroo-dashboard) | Dashboard controller, filters and Blazor blocks: stats, gauges, charts, tables and feeds |
| [Klyroo.Display](https://github.com/klyroo/klyroo-display) | Code highlighting, secret and file list components, media player controls and file preview |
| [Klyroo.Spreadsheet](https://github.com/klyroo/klyroo-spreadsheet) | Import wizard for CSV, TSV, Excel and pasted data, with column and value mapping |
| [Klyroo.Guides](https://github.com/klyroo/klyroo-guides) | In-app guides: step-by-step tours across pages, a getting started checklist and progress per user |
| [Klyroo.Agent](https://github.com/klyroo/klyroo-agent) | Bridge that lets AI agents read and act on Klyroo forms, dashboards and imports |
| **[Klyroo.Hotkey](https://github.com/klyroo/klyroo-hotkey)** | Server-side .NET client for Hotkey cloud browsers, human handoffs and signed webhooks |
| [Klyroo.Stack](https://github.com/klyroo/klyroo-stack) | Meta-package, MCP documentation server and `dotnet new` templates |

## Contributing

Klyroo.Hotkey is built in the open, and a contribution of any size helps, from a typo in a guide to a missing API operation. A few places to start:

- **Pick a [good first issue](https://github.com/Klyroo/klyroo-hotkey/issues?q=is%3Aopen+label%3A%22good+first+issue%22).** Each one names the files to touch and how to check the result, and you can ask questions on the issue itself.
- **Pin down a documented rule with a test.** The guides and the FAQ promise argument checks that no test in `tests/Klyroo.Hotkey.Tests` exercises yet: `CreateAskAsync` (one tab or one URL, a timeout from 1 to 1440 minutes) and the HTTPS-only webhook URLs of `CreateWebhookEndpointAsync`. A test that fails if one of them breaks is a complete pull request.
- **Improve the documentation.** Every page of [hotkey.klyroo.xyz](https://hotkey.klyroo.xyz/) has an "Edit this page" link to its Markdown file in `docs/`, and most public members of `HotkeyClient` still have no XML documentation, so IntelliSense shows nothing for them.
- **Join the community on [Discord](https://klyroo.xyz/discord/).** Ask for help, show what you build with Klyroo, and talk with the people who write it.
- **Report what surprised you.** A bug report with a minimal reproduction, or a question in [Discussions](https://github.com/Klyroo/klyroo-hotkey/discussions), shows us where the library or its docs fall short.

[CONTRIBUTING.md](https://github.com/klyroo/klyroo-hotkey/blob/main/CONTRIBUTING.md) walks you from a fresh clone to an open pull request, with a map of the code. Please follow the [code of conduct](https://github.com/klyroo/klyroo-hotkey/blob/main/CODE_OF_CONDUCT.md), and report security issues privately as described in [SECURITY.md](https://github.com/klyroo/klyroo-hotkey/blob/main/SECURITY.md).

The [contributor graph](https://github.com/Klyroo/klyroo-hotkey/graphs/contributors) lists everyone who has helped build Klyroo.Hotkey.

[![Contributors to Klyroo.Hotkey](https://contrib.rocks/image?repo=Klyroo/klyroo-hotkey)](https://github.com/Klyroo/klyroo-hotkey/graphs/contributors)

## License

MIT. See [LICENSE](LICENSE).
