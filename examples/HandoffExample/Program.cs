using System.Net;
using System.Security.Cryptography;
using System.Text;
using Klyroo.Hotkey;

// A human handoff from end to end: one browser per user, an ask, the signed webhook that ends it, and a long rate limit.
// The answers of Hotkey are simulated in this process, so it needs no account and no key, and calls no network:
// dotnet run --project examples/HandoffExample
// In your server, register the real client with AddKlyrooHotkey and keep the rest as it is.
const string webhookSecret = "whsec_example";
using var http = new HttpClient(new SimulatedHotkey());
var hotkey = new HotkeyClient(http, "hk_example");

// 1. One browser per user. The second call loses the race (409 browser_exists) and gets the browser of the first.
var settings = new BrowserCreate(ExternalId: "user_829", TimeZone: "Europe/Paris", Languages: ["fr-FR"]);
var browser = await hotkey.GetOrCreateBrowserAsync(settings, idempotencyKey: "provision:user_829");
var again = await hotkey.GetOrCreateBrowserAsync(settings, idempotencyKey: "provision:user_829:retry");
Console.WriteLine($"Browser {browser.Id} for {browser.ExternalId}, same browser on a second call: {again.Id == browser.Id}");

// 2. Ask the user to sign in. The link is private: send it to that user only. ToString() of an ask does not print it.
var ask = await hotkey.CreateAskAsync(
    new AskCreate(browser.Id, "Sign in to your reporting portal", Url: new Uri("https://reports.example.com/sign-in"), TimeoutMinutes: 15),
    idempotencyKey: "handoff:report-42");
Console.WriteLine($"Ask {ask.Id} is {ask.Status}, link to deliver: {ask.Link is not null}, printed as: {ask}");

// 3. The user is done, and Hotkey calls your webhook. Check the raw bytes before you read them, and handle an event once.
var handled = new HashSet<string>(); // a unique index in your database
var body = Encoding.UTF8.GetBytes(
    $$$"""{"id":"evt_1","type":"ask.done","created":"2026-12-01T10:00:00Z","browser":{"id":"{{{browser.Id}}}"},"data":{"id":"{{{ask.Id}}}"}}""");
var signature = Sign(body, DateTimeOffset.UtcNow);
Console.WriteLine($"Delivery: {Receive(body, signature)}");
Console.WriteLine($"Same delivery again: {Receive(body, signature)}");
Console.WriteLine($"Altered delivery: {Receive([.. body, (byte)' '], signature)}");
Console.WriteLine($"Delivery of an hour ago: {Receive(body, Sign(body, DateTimeOffset.UtcNow.AddHours(-1)))}");

// 4. Short faults are retried by the client. A long delay comes back to you, for your job queue.
try
{
    await hotkey.CreateAskAsync(new AskCreate(browser.Id, "Approve the export", Tab: 1), idempotencyKey: "handoff:report-43");
}
catch (HotkeyException error) when (error.RetryAfter is { } delay)
{
    Console.WriteLine($"Rate limited ({error.Code}): try again in {delay.TotalMinutes} minutes");
}

string Receive(byte[] rawBody, string header)
{
    if (HotkeyWebhook.VerifyAndRead(rawBody, header, webhookSecret) is not { } delivery) return "refused (401)";
    return handled.Add(delivery.Id) ? $"{delivery.Type}, resume the workflow (200)" : "already handled (200)";
}

// What Hotkey does on its side. Your code never signs a delivery, except in a test.
static string Sign(byte[] rawBody, DateTimeOffset at)
{
    var seconds = at.ToUnixTimeSeconds();
    byte[] signed = [.. Encoding.UTF8.GetBytes($"{seconds}."), .. rawBody];
    return $"t={seconds},v1={Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(webhookSecret), signed))}";
}

/// <summary>Answers the four calls of this example in memory, with the shapes of the Hotkey API.</summary>
internal sealed class SimulatedHotkey : HttpMessageHandler
{
    private const string Browser = """{"id":"brw_1","name":"user_829","external_id":"user_829","state":"asleep","agent":"idle","waiting_asks":0}""";
    private int _browsers;
    private int _asks;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult((request.Method.Method, request.RequestUri!.AbsolutePath) switch
        {
            ("POST", "/v1/browsers") => _browsers++ == 0
                ? Json(HttpStatusCode.Created, Browser)
                : Json(HttpStatusCode.Conflict, """{"error":{"code":"browser_exists","browser":"brw_1"}}"""),
            ("GET", "/v1/browsers/brw_1") => Json(HttpStatusCode.OK, Browser),
            ("POST", "/v1/asks") => _asks++ == 0
                ? Json(HttpStatusCode.Created, """{"id":"ask_1","browser":{"id":"brw_1"},"status":"waiting","tab":1,"link":"https://hand.example.com/one-time"}""")
                : Json(HttpStatusCode.TooManyRequests, """{"error":{"code":"rate_limited","retry_after":600}}"""),
            _ => Json(HttpStatusCode.NotFound, """{"error":{"code":"not_found"}}"""),
        });

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
