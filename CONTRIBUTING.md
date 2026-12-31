# Contributing to klyroo-hotkey

Thanks for helping build Klyroo. This guide takes you from a fresh clone to a merged pull request: what kind of help is most useful, how to get a working build, where the code lives, and what a reviewer looks for. Klyroo is a family of independent repositories, each with its own issues, tests, versions and releases, so a change usually belongs to exactly one of them. This one is **Klyroo.Hotkey**, the server-side .NET client for Hotkey cloud browsers, human handoffs and signed webhooks.

## Ways to contribute

You do not need to write C# to make a difference here, and none of these needs permission first:

| Contribution | Where to start | Good to know |
| :--- | :--- | :--- |
| Fix a small, well-scoped problem | Issues labelled [good first issue](https://github.com/Klyroo/klyroo-hotkey/issues?q=is%3Aopen+label%3A%22good+first+issue%22) | Each one names the files involved and how to check the result. Comment on it to say you are taking it. |
| Add a test | `tests/Klyroo.Hotkey.Tests` (xUnit v3) | The argument checks of `CreateAskAsync` and the webhook URL checks of `CreateWebhookEndpointAsync` are documented in the guides and the FAQ but no test calls those methods yet. A test that pins down a documented behavior is always welcome. |
| Improve the API documentation | `src/Klyroo.Hotkey` | Every public type and member has XML documentation, and the build fails on a public member without it (`CS1591`). A clearer sentence or a missing `<exception>` is a complete pull request. |
| Improve the docs | `README.md` and `docs/` | Every page of [hotkey.klyroo.xyz](https://hotkey.klyroo.xyz/) links to its source with "Edit this page". A clearer sentence, a missing step or a fixed example all count. |
| Cover more of the Hotkey API | `src/Klyroo.Hotkey/HotkeyClient.cs` and `Contracts.cs` | Compare the client with the [Hotkey HTTP API](https://docs.hotkey.so/api); an endpoint or a field the client does not expose is a good issue to open, then fix. |
| Help someone else | [Discord](https://klyroo.xyz/discord/), [Discussions](https://github.com/Klyroo/klyroo-hotkey/discussions) and open issues | Reproducing a reported bug, or answering a question you know the answer to, saves a maintainer time. |

For anything larger than a bug fix (a new operation, a new parameter, a change of behavior), open an issue or a discussion first so the design is agreed before you write code. That conversation avoids a pull request that cannot be merged as written.

## Your first pull request

1. **Clone the repository.** `Klyroo.Hotkey` has no project reference to another Klyroo repository, so this repository builds and tests on its own. The documentation site and the playground live in `klyroo-stack` and need every library side by side, so if you want to preview the site, clone the whole family in one folder:

   ```bash
   mkdir klyroo && cd klyroo
   for r in ui query db table form dashboard display spreadsheet guides agent hotkey stack; do
     git clone https://github.com/klyroo/klyroo-$r.git
   done
   cd klyroo-hotkey
   ```

   Fork `klyroo-hotkey` on GitHub first if you do not have write access, and clone your fork in its place.

2. **Install the .NET 11 SDK.** `global.json` pins 11.0.100 and rolls forward to the latest feature band. Install it from [dot.net](https://dot.net). The package also targets `net10.0`, and CI installs the .NET 10 SDK next to it, so install both to run the tests on both target frameworks.

3. **Build and run the tests** to confirm your setup before you change anything:

   ```bash
   dotnet build Klyroo.Hotkey.slnx -c Release
   dotnet test Klyroo.Hotkey.slnx -c Release --no-build
   ```

4. **Branch, change, test.** Name the branch after the change (`fix/ask-timeout-check`, `docs/embed-origins-example`), make the change with a test, and run the tests again. The tests never call Hotkey: they give `HotkeyClient` an `HttpClient` over a stub `HttpMessageHandler`, so no API key or network access is needed.

5. **Format and open the pull request.** Run `dotnet format Klyroo.Hotkey.slnx --include src/ tests/` on the files you touched, push, and open a pull request against `main`. The template lists what the reviewer will check.

## How the code is organised

```mermaid
flowchart LR
    MEH["Microsoft.Extensions.Http<br/>and Logging.Abstractions<br/>(NuGet)"] --> H["Klyroo.Hotkey<br/>HotkeyClient, HotkeyWebhook, contracts"]
    H --> T["Klyroo.Hotkey.Tests<br/>xUnit v3"]
    H --> PG["Klyroo.Playground<br/>(klyroo-stack)"]
    H --> SC["Klyroo.Stack.Site.Client<br/>(klyroo-stack)"]
```

`Klyroo.Hotkey` is one class library with no UI dependency. It targets `net10.0` and `net11.0`, sets `IsAotCompatible` and `IsTrimmable`, and CI builds it with the NativeAOT and trimming analyzers, so code there must not use reflection that the trimmer cannot see: every type sent or received goes through the source-generated `HotkeyJsonContext`. Two projects of klyroo-stack, the playground and the hub site, reference it by relative path (`../klyroo-hotkey/src/Klyroo.Hotkey`), so a change to a public signature can break their build.

| Path | What lives there |
| :--- | :--- |
| `src/Klyroo.Hotkey/HotkeyClient.cs` | The public operations: workspace, browsers, tabs, asks, sign-ins, embeds, downloads, events, usage, agent keys and webhook endpoints, with their argument checks. |
| `src/Klyroo.Hotkey/HotkeyClient.Transport.cs` | The HTTP side: the base address, the bearer and `Idempotency-Key` headers, the retry loop, error reading (bounded to 64 KiB), query strings, paging and the resource ID and header token checks. |
| `src/Klyroo.Hotkey/IHotkeyClient.cs` | The same operations as an interface, for DI and test doubles. A new public operation must be added here: a test compares the two. |
| `src/Klyroo.Hotkey/HotkeyClientOptions.cs` | The base address, the retries, the clock and the size limit, with their checks. |
| `src/Klyroo.Hotkey/HotkeyDiagnostics.cs` | The activity source, the meter and the log messages. A new tag must not hold a secret, an identifier or content: `HotkeyDiagnosticsTests.cs` checks it. |
| `src/Klyroo.Hotkey/HotkeyDownloadStream.cs` | The stream of an opened download, with its metadata. |
| `src/Klyroo.Hotkey/Contracts.cs` | The request and response models. Types that carry a link, a token or a secret are classes rather than records, so their `ToString()` does not print it. |
| `src/Klyroo.Hotkey/HotkeyJsonContext.cs` | The source-generated `System.Text.Json` context (snake_case names, nulls omitted). It is public; a type that is not goes in `HotkeyBodyJsonContext`, in the same file. A new contract type must be added here. |
| `src/Klyroo.Hotkey/HotkeyWebhook.cs` | `VerifyAndRead`, `VerifyAndReadAsync` and `TryVerifyAndRead`: the HMAC-SHA256 check of the raw body, the five-minute window and the parsing of the event. |
| `src/Klyroo.Hotkey/HotkeyServiceCollectionExtensions.cs` | `AddKlyrooHotkey`: the named `HttpClient`, its `SocketsHttpHandler` settings and the typed client. |
| `src/Klyroo.Hotkey/HotkeyException.cs` | The error type, with the Hotkey error code, request ID, retry delay and existing browser ID. |
| `tests/Klyroo.Hotkey.Tests` | `HotkeyTests.cs` (registration, retries, conflicts, paging, downloads, webhooks), `HotkeySecurityTests.cs` (header injection, path injection, bounded error bodies, webhook replay and tampering), `HotkeyDownloadTests.cs` (interrupted copies, files, opened streams), `HotkeyOptionsTests.cs` (address, retries, registration), `HotkeyPollingTests.cs` (enumerations, waiting for an ask), `HotkeyWebhookTests.cs` (reasons, segments and streams) and `HotkeyDiagnosticsTests.cs` (traces, metrics, logs and what they must not hold). `TestSupport.cs` has the fake handler to reuse. |
| `examples/HandoffExample` | A console app that runs a handoff from end to end against simulated answers, with no key. CI runs it. |
| `skills/klyroo-hotkey/SKILL.md` | The skill file that tells AI coding agents how to use the package. |
| `assets/hotkey.png` | The package icon, packed into the `.nupkg`. |
| `build/Version.props` | The package version (`VersionPrefix` and `VersionSuffix`). |
| `docs/` | The pages of [hotkey.klyroo.xyz](https://hotkey.klyroo.xyz/). |

[Concepts](docs/concepts.md) explains the security boundary, the two kinds of keys and the retry rules, and is the best page to read before a change to the transport or the webhook verifier.

## Build, test, format

```bash
dotnet build Klyroo.Hotkey.slnx -c Release
dotnet test Klyroo.Hotkey.slnx -c Release --no-build
dotnet format Klyroo.Hotkey.slnx --include src/ tests/ examples/   # fix formatting of the files you touched
dotnet format Klyroo.Hotkey.slnx --verify-no-changes   # the formatting check CI runs
dotnet build src/Klyroo.Hotkey/Klyroo.Hotkey.csproj -c Release -p:EnableAotAnalyzer=true -p:EnableTrimAnalyzer=true   # the AOT and trimming check CI runs
dotnet pack Klyroo.Hotkey.slnx -c Release --no-build -o ./artifacts/nupkgs   # the package CI builds
```

The build treats warnings as errors and nullable reference types are enabled everywhere: fix a warning instead of suppressing it, and justify any `#pragma` or `[SuppressMessage]` in the code. The tests run on the Microsoft Testing Platform (`global.json`), once per target framework.

## The API reference and the public API

`docs/api-reference.md` lists every public type and member of `Klyroo.Hotkey` with a one-line description. No tool in this repository writes it, so a pull request that adds, renames or changes a public member updates its row in the same pull request.

A security-sensitive behavior (the webhook verifier, the header and ID checks, the retry rules, what `ToString()` prints) comes with a test in `HotkeySecurityTests.cs` or `HotkeyTests.cs`, and the guides and the FAQ say what the user can rely on. Read [SECURITY.md](./SECURITY.md) before you change one of them.

## Documentation site

`README.md` and the pages of `docs/` are published as a site at https://hotkey.klyroo.xyz/ by `.github/workflows/docs.yml`, on every push to `main` that touches them. The site reads the files as they are (the title of a page is its first heading), so edit the Markdown. What the Markdown cannot say is in `docs/site.yml`: the title and tagline of the home page, the install command, the NuGet package linked from the header, the order and grouping of the pages and the accent color. The site itself is built from the klyroo-stack repository (`docs-site/`, whose README lists every setting).

A few rules keep the README and the site in agreement:

- The site does not render raw HTML, so write plain Markdown.
- The home page reads the `Features` list, the `Packages` table and the `Klyroo ecosystem` table of the README: keep their headings and their shape.
- A line made only of linked images (the badges, the screenshot, the contributors) is shown on GitHub and left out of the site, which has its own header and demonstration.
- Images use absolute `https://` addresses, and an image stored in the repository is linked through `https://raw.githubusercontent.com/...`: the site does not serve files from the repository.

Preview it from the folder that holds this repository and the other Klyroo repositories (the clone loop above):

```bash
dotnet run -c Release --project klyroo-stack/docs-site/Klyroo.Docs.Site -- --repo klyroo-hotkey   # http://localhost:5000/
```

The build of the site stops on a link, an anchor or a file that leads nowhere, so a link to another page of `docs/` or to a file of the repository has to be right.

## Workflow

1. **Discuss first** for anything larger than a bug fix: open an issue (or comment on an existing one) so the design is agreed before you write code.
2. **Fork and branch** from `main`. Name the branch after the change: `feat/<short-topic>`, `fix/<short-topic>`, `docs/<short-topic>`, `refactor/...`, `test/...`, `ci/...` or `chore/...`.
3. **Commit** with [Conventional Commits](https://www.conventionalcommits.org/):

   ```text
   <type>(<optional scope>): <summary in the imperative, lower case, no period>

   <body: what and why, wrapped at 100 columns>

   BREAKING CHANGE: <what breaks and how to migrate>   # only when it applies
   ```

   Types: `feat`, `fix`, `docs`, `refactor`, `perf`, `test`, `build`, `ci`, `chore`. A `!` after the type (`feat!:`) or a `BREAKING CHANGE:` footer marks a breaking change.
4. **Open a pull request** against `main` and fill in the template. A draft pull request is a good way to ask for early feedback on a direction.

## What a pull request needs

- **One concern per pull request.** Unrelated refactors or reformatting go in their own pull request.
- **Tests.** A bug fix comes with a test that fails without it; a feature comes with tests of its public behavior. Never delete or disable a test to make a build pass: fix the cause, or explain in the pull request why the test was wrong.
- **Public API.** A new public type or member has XML documentation and a row in `docs/api-reference.md`. A change to a public API is called out in the pull request; a breaking one needs a `BREAKING CHANGE:` footer and an entry in `CHANGELOG.md`.
- **Documentation.** Update `README.md` and `docs/` when behavior or usage changes. Examples must compile against the real API: never document an API that does not exist.
- **Changelog.** Add a line under `## [Unreleased]` in `CHANGELOG.md` for any user-visible change.
- **CI is green**: formatting (`dotnet format --verify-no-changes`), build, tests, the NativeAOT and trimming analyzers, packaging and the check of the NuGet metadata (`.github/workflows/ci.yml`).

## Review

A maintainer reviews every pull request. Expect questions about the public API, credential handling (keys, links, tokens and secrets must not reach logs or clients), retry and idempotency behavior, and NativeAOT compatibility: they are the places where a change that works in one app can break another, or leak a secret. At least one maintainer approval and a green CI are required; the pull request is squash-merged, so its title must be a valid Conventional Commit. If a review asks for changes, push new commits to the same branch rather than force-pushing, so the reviewer can see what changed since their last pass.

## Versioning and releases

Klyroo.Hotkey follows [Semantic Versioning](https://semver.org/). While the version is `0.x`, minor versions may contain breaking changes, always listed in the changelog. [Versioning and migration](https://github.com/Klyroo/klyroo-stack/blob/main/docs/versioning.md) has the full policy: what the promise covers and how an API is removed. The version lives in `build/Version.props` (`VersionPrefix` / `VersionSuffix`) and is the same in the twelve Klyroo repositories, which release together. Maintainers release by bumping it in each of them, moving the `Unreleased` changelog entries under the new version, and running `build/tag-release.sh` from klyroo-stack: it checks that every repository is ready to release that version, then `--tag` creates the `v<version>` tags without pushing them. Pushing the tag starts `.github/workflows/release.yml`, which checks that the tag matches the version, builds, tests, packs, verifies the NuGet metadata, and waits for approval in the `nuget` environment before publishing to NuGet (Trusted Publishing, with a build provenance attestation) and creating the GitHub Release from the `CHANGELOG.md` section of that version.

## Issues

- **Bug**: use the bug template, with the package version, the hosting environment, and a minimal reproduction.
- **Feature**: use the feature template and describe the problem before the solution.
- **Documentation**: use the documentation template, with the page and what is wrong or missing.
- **Security**: never in a public issue; follow [SECURITY.md](./SECURITY.md).
- **Question**: ask on [Discord](https://klyroo.xyz/discord/) for a quick answer, or in [GitHub Discussions](https://github.com/Klyroo/klyroo-hotkey/discussions) when the answer should stay findable.

## Recognition

Once your first pull request is merged, your name appears in the [contributor graph](https://github.com/Klyroo/klyroo-hotkey/graphs/contributors) of the repository, and in the contributors image of the README the next time contrib.rocks refreshes it.

By contributing you agree that your contribution is licensed under the [MIT License](./LICENSE) and that you follow the [Code of Conduct](./CODE_OF_CONDUCT.md).
