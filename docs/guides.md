# Browser workflows

Manage browser profiles and expiring handoffs from a backend that already knows which user owns each browser. For setup, see [Getting started](getting-started.md).

## Reuse a browser per user

Use the stable ID of the authenticated user as your external ID. Store the Hotkey browser ID in your own account mapping. Reuse the same operation ID and request body if a provisioning request is retried.

```csharp
var browser = await hotkey.GetOrCreateBrowserAsync(
    new BrowserCreate(ExternalId: userId, TimeZone: "Europe/Paris"),
    idempotencyKey: provisioningOperationId,
    cancellationToken: cancellationToken);
```

## Hand a step to a person

Resolve the browser ID from the server-side mapping before calling `CreateAskAsync`. Deliver the returned link only to the authorized user. If a pending link expires, `RenewAskLinkAsync` issues a replacement and invalidates the old one. Use `GetAskAsync` to check the state or receive the result through a webhook.

## Verify an event

Read the raw HTTP request body before parsing JSON, and pass those bytes with the signature header to `HotkeyWebhook.VerifyAndRead`.

```csharp
var delivery = HotkeyWebhook.VerifyAndRead(rawBody, signatureHeader, webhookSecret);
```

Reject a null result. Use the verified event ID to deduplicate delivery in durable storage and acknowledge successful receipt. Match the browser on the event to your server-side account mapping before updating the workflow.

## Embed a live view

Allow the application's origin in the Hotkey workspace. Create an embed with `CreateEmbedAsync` for the authorized browser and deliver its short-lived URL from your backend to the connected user. The default mode is view-only. Call `RevokeEmbedAsync` when you need to end access early.

See the [Hotkey embed contract](https://docs.hotkey.so/embed) and [webhook delivery contract](https://docs.hotkey.so/webhooks).
