# Platforms

Where `Klyroo.Hotkey` runs, what its project file declares, and how Blazor and .NET MAUI apps connect to it.

## What the csproj file declares

| Property | `Klyroo.Hotkey` |
| :--- | :--- |
| Target framework | `net10.0` |
| `IsAotCompatible` | not set |
| `IsTrimmable` | not set |
| `SupportedPlatform` | none declared (plain .NET 10 class library) |
| Dependencies | `Microsoft.Extensions.Http` (`10.0.15`) |

## Server-side hosting model

`Klyroo.Hotkey` is a **server-side** library. It requires a Hotkey API key (`Bearer` token) and, for webhooks, a webhook signing secret. Run it in:

- An **ASP.NET Core** backend or minimal API
- The **server project** of a Blazor Web App (Static SSR, Interactive Server, WebAssembly or Auto)
- A **.NET background worker** or console service

Do **not** register `AddKlyrooHotkey` or embed API keys in a Blazor WebAssembly `.Client` project or inside a .NET MAUI client binary.

## Connecting Blazor and .NET MAUI frontends

| App model | Where `Klyroo.Hotkey` runs | What the frontend receives |
| :--- | :--- | :--- |
| Blazor Static SSR / Interactive Server | Server project (`Program.cs`) | Workflow status, authorized handoff link or short-lived embed URL for the signed-in user |
| Blazor WebAssembly / Auto | Server project only (never `.Client`) | Responses from your authenticated backend API endpoints |
| .NET MAUI Blazor Hybrid | Your backend API | Status and authorized links/embeds over HTTPS from your backend |
| Native .NET MAUI | Your backend API | Status and authorized links/embeds over HTTPS from your backend |

Because `Klyroo.Hotkey` has no dependency on Razor, Blazor or MAUI, the same backend endpoints serve any Klyroo frontend.

## NativeAOT and trimming

`Klyroo.Hotkey` currently uses `System.Text.Json` reflection-based serialization (`ReadFromJsonAsync<T>` / `JsonSerializer.SerializeToUtf8Bytes`) and does not declare `IsAotCompatible` or `IsTrimmable`. Standard JIT and ReadyToRun server deployments on Linux, macOS and Windows are supported; test thoroughly before enabling aggressive trimming or `PublishAot`.
