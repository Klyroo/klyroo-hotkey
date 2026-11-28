# Getting started

Install `Klyroo.Hotkey` in your .NET 10 backend, register the typed HTTP client, provision one persistent cloud browser per user, request a human handoff and verify the signed webhook that resumes your workflow.

## Prerequisites

- The **.NET 10 SDK** and a server-side host (`net10.0` ASP.NET Core API, Blazor Web App server project, or background worker).
- A **Hotkey** workspace API key and webhook endpoint secret stored in server-side secret configuration (never shipped to a browser or mobile client).

## 1. Build and install the package

`Klyroo.Hotkey` is packaged independently from this repository. Pack it to a local folder and add it to your server project:

```bash
git clone https://github.com/Klyroo/klyroo-hotkey.git
cd klyroo-hotkey
dotnet pack src/Klyroo.Hotkey -c Release -o artifacts
dotnet add /path/to/Server.csproj package Klyroo.Hotkey --version 0.1.0-preview.1 --no-restore
dotnet restore /path/to/Server.csproj --source "$PWD/artifacts" --source https://api.nuget.org/v3/index.json
```

## 2. Register the client

Store your key in server configuration (`Hotkey__ApiKey` in environment variables or user secrets) and register `HotkeyClient` in the server project's `Program.cs`:

```csharp title="Program.cs"
using Klyroo.Hotkey;

builder.Services.AddKlyrooHotkey(
    services => services.GetRequiredService<IConfiguration>()["Hotkey:ApiKey"]
        ?? throw new InvalidOperationException("Missing server setting Hotkey:ApiKey."));
```

`AddKlyrooHotkey` configures a named `HttpClient` (`"Klyroo.Hotkey"`) with redirects and cookies disabled and binds `HotkeyClient` as a typed client.

## 3. Provision a browser and request a handoff

In an authenticated server endpoint, resolve the current user's stable ID on the server and map it to their Hotkey browser:

```csharp title="ReportingEndpoints.cs"
using Klyroo.Hotkey;

var browser = await hotkey.GetOrCreateBrowserAsync(
    new BrowserCreate(
        ExternalId: userId,
        TimeZone: "Europe/Paris",
        Languages: ["fr-FR"]),
    idempotencyKey: provisioningOperationId,
    cancellationToken: cancellationToken);

var ask = await hotkey.CreateAskAsync(
    new AskCreate(
        Browser: browser.Id,
        Reason: "Sign in to your reporting portal",
        Url: new Uri("https://reports.example.com/sign-in")),
    idempotencyKey: handoffOperationId,
    cancellationToken: cancellationToken);
```

Store `browser.Id` in your server-side account mapping. Deliver `ask.Link` only to the authenticated session of the user who owns that browser.

## 4. Verify the signed webhook

When the person finishes the handoff, Hotkey delivers a signed event to your webhook endpoint. Read the raw request bytes **before** parsing JSON and verify them with `HotkeyWebhook.VerifyAndRead`:

```csharp title="HotkeyWebhookEndpoint.cs"
using Klyroo.Hotkey;

app.MapPost("/webhooks/hotkey", async (HttpRequest request, IConfiguration config) =>
{
    using var buffer = new MemoryStream();
    await request.Body.CopyToAsync(buffer);
    var signature = request.Headers["Hotkey-Signature"].ToString();
    var secret = config["Hotkey:WebhookSecret"]
        ?? throw new InvalidOperationException("Missing server setting Hotkey:WebhookSecret.");

    var delivery = HotkeyWebhook.VerifyAndRead(buffer.ToArray(), signature, secret);
    if (delivery is null)
        return Results.Unauthorized();

    // Deduplicate on delivery.Id in durable storage before updating workflow state.
    return Results.Ok();
});
```

## 5. Connect it to Klyroo.Stack

`Klyroo.Hotkey` runs alongside `AddKlyrooStack()` in a Blazor Web or .NET MAUI backend. Follow the [Klyroo.Stack integration guide](https://klyroo.github.io/klyroo-stack/hotkey/) for full registration alongside Klyroo UI components.

## Next steps

- [Guides](guides.md): idempotent provisioning, handoff renewal, webhook deduplication, live-view embeds, downloads, usage exports, scoped keys and unit testing.
- [Concepts](concepts.md): server-side ownership, workspace vs browser-scoped keys, retry rules and HMAC-SHA256 verification.
- [Platforms](platforms.md): server hosting, Blazor render modes, .NET MAUI clients and trimming.
- [API reference](api-reference.md): every public type, property and method in `Klyroo.Hotkey`.
- [FAQ](faq.md): troubleshooting, known limitations and common questions.
