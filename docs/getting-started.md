# Connect Klyroo.Hotkey

Install the Hotkey client in your .NET 10 backend. It can run alongside Klyroo.Stack and serve a Blazor or MAUI frontend through your own API.

## Build the package

```bash
git clone https://github.com/Klyroo/klyroo-hotkey.git
cd klyroo-hotkey
dotnet pack src/Klyroo.Hotkey -c Release -o artifacts
dotnet add /path/to/Server.csproj package Klyroo.Hotkey --version 0.1.0-preview.1 --no-restore
dotnet restore /path/to/Server.csproj --source "$PWD/artifacts" --source https://api.nuget.org/v3/index.json
```

## Register the client

Set `Hotkey__ApiKey` in server-side secret configuration. Register the client in the server project.

```csharp
using Klyroo.Hotkey;

builder.Services.AddKlyrooHotkey(
    services => services.GetRequiredService<IConfiguration>()["Hotkey:ApiKey"]
        ?? throw new InvalidOperationException("Missing server setting Hotkey:ApiKey."));
```

Resolve each browser from the authenticated user's server-side mapping. Use a workspace key for provisioning and a browser-scoped key for user-specific operations.

## Connect it to Klyroo.Stack

Follow the [Klyroo.Stack integration guide](https://klyroo.github.io/klyroo-stack/hotkey/) for registration alongside `AddKlyrooStack()`, handoff and webhook processing.
