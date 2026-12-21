using System.Net;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace Klyroo.Hotkey.Tests;

public sealed class HotkeySecurityTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("key\r\nX-Injected: evil")]
    [InlineData("key\nX-Injected: evil")]
    [InlineData("key\0null")]
    [InlineData("hk_t\u00ebst")]
    [InlineData("hk_\u2028key")]
    public void ClientConstructorRejectsControlCharactersAndBlankApiKeys(string badKey)
    {
        using var http = new HttpClient();
        Assert.ThrowsAny<ArgumentException>(() => new HotkeyClient(http, badKey));
    }

    [Theory]
    [InlineData("idem\r\nX-Evil: 1")]
    [InlineData("idem\nX-Evil: 1")]
    [InlineData("idem\0bad")]
    [InlineData("id\u00e9m")]
    public async Task MutatingRequestsRejectHeaderInjectionInIdempotencyKey(string badKey)
    {
        using var http = new HttpClient(new StubHandler((_, _) => throw new InvalidOperationException("Must not send")));
        var client = new HotkeyClient(http, "valid-key");

        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            client.CreateBrowserAsync(new BrowserCreate(ExternalId: "u1"), badKey, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("../admin")]
    [InlineData("brw_1/../../secret")]
    [InlineData("brw_1?extra=1")]
    [InlineData("brw_1#frag")]
    public async Task ResourceIdentifiersRejectPathTraversalAndQueryInjection(string maliciousId)
    {
        using var http = new HttpClient(new StubHandler((_, _) => throw new InvalidOperationException("Must not send")));
        var client = new HotkeyClient(http, "valid-key");

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.GetBrowserAsync(maliciousId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OversizedErrorBodiesAreBoundedTo64KiB()
    {
        var hugePayload = new string('A', 256 * 1024);
        using var http = new HttpClient(new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent(hugePayload, Encoding.UTF8, "text/plain")
        })));

        var error = await Assert.ThrowsAsync<HotkeyException>(() =>
            new HotkeyClient(http, "valid-key").GetBrowserAsync("brw_1", TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
        Assert.True(error.Message.Length <= 65 * 1024);
    }

    [Theory]
    [InlineData(-301)]
    [InlineData(301)]
    public void WebhookRejectsReplayAndFutureTimestampsOutsideWindow(int offsetSeconds)
    {
        var now = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        var ts = now.AddSeconds(offsetSeconds).ToUnixTimeSeconds();
        var body = """{"id":"evt_1","type":"browser.ready"}"""u8;
        var sig = Sign(ts, body, "whsec_test");

        Assert.Null(HotkeyWebhook.VerifyAndRead(body, sig, "whsec_test", now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v1=deadbeef")]
    [InlineData("t=abc,v1=0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("t=1700000000,v1=zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    [InlineData("t=1700000000,v1=0123")]
    public void WebhookRejectsMalformedSignatures(string? badSignature)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_700_000_000);
        var body = """{"id":"evt_1","type":"browser.ready"}"""u8;

        Assert.Null(HotkeyWebhook.VerifyAndRead(body, badSignature, "whsec_test", now));
    }

    [Fact]
    public void WebhookRejectsTamperedBodyOrWrongSecretAndHandlesLongSecret()
    {
        var now = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        var ts = now.ToUnixTimeSeconds();
        var longSecret = new string('s', 400);
        var body = """{"id":"evt_long","type":"browser.ready"}"""u8;
        var sig = Sign(ts, body, longSecret);

        var ok = HotkeyWebhook.VerifyAndRead(body, sig, longSecret, now);
        Assert.NotNull(ok);
        Assert.Equal("evt_long", ok!.Id);

        var tampered = """{"id":"evt_evil","type":"browser.ready"}"""u8;
        Assert.Null(HotkeyWebhook.VerifyAndRead(tampered, sig, longSecret, now));
        Assert.Null(HotkeyWebhook.VerifyAndRead(body, sig, new string('x', 400), now));
    }

    [Theory]
    [InlineData("{not-json")]
    [InlineData("""{"id":"","type":"browser.ready"}""")]
    [InlineData("""{"id":"evt_1","type":""}""")]
    public void WebhookRejectsInvalidOrIncompleteJsonEvenWithValidSignature(string payload)
    {
        var now = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        var ts = now.ToUnixTimeSeconds();
        var bytes = Encoding.UTF8.GetBytes(payload);
        var sig = Sign(ts, bytes, "whsec_test");

        Assert.Null(HotkeyWebhook.VerifyAndRead(bytes, sig, "whsec_test", now));
    }

    private static string Sign(long timestamp, ReadOnlySpan<byte> body, string secret)
    {
        var prefix = Encoding.ASCII.GetBytes($"{timestamp}.");
        var message = new byte[prefix.Length + body.Length];
        prefix.CopyTo(message, 0);
        body.CopyTo(message.AsSpan(prefix.Length));
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), message);
        return $"t={timestamp},v1={Convert.ToHexStringLower(hash)}";
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }
}
