using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Klyroo.Hotkey.Tests;

public sealed class HotkeyTests
{
    [Fact]
    public async Task HostRegistrationResolvesTheClientAndUsesTheConfiguredKey()
    {
        var services = new ServiceCollection();
        services.AddKlyrooHotkey(_ => "configured-test-key")
            .ConfigurePrimaryHttpMessageHandler(() => new Stub((request, _) =>
            {
                Assert.Equal("configured-test-key", request.Headers.Authorization?.Parameter);
                return Task.FromResult(Json(HttpStatusCode.OK, """{"id":"brw_example"}"""));
            }));
        using var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<HotkeyClient>();
        var browser = await client.GetBrowserAsync("brw_example", TestContext.Current.CancellationToken);
        Assert.Equal("brw_example", browser.Id);
    }

    [Fact]
    public void HostRegistrationConfiguresHardenedSocketsHandlerWithAllDecompression()
    {
        var services = new ServiceCollection();
        services.AddKlyrooHotkey(_ => "configured-test-key");
        using var provider = services.BuildServiceProvider();

        var factory = provider.GetRequiredService<IHttpMessageHandlerFactory>();
        using var handler = factory.CreateHandler("Klyroo.Hotkey");
        var inner = handler;
        while (inner is DelegatingHandler delegating && delegating.InnerHandler is not null)
        {
            inner = delegating.InnerHandler;
        }

        var sockets = Assert.IsType<SocketsHttpHandler>(inner);
        Assert.False(sockets.AllowAutoRedirect);
        Assert.False(sockets.UseCookies);
        Assert.Equal(DecompressionMethods.All, sockets.AutomaticDecompression);
#if NET11_0_OR_GREATER
        Assert.True(sockets.AutomaticDecompression.HasFlag(DecompressionMethods.Zstandard));
#endif
    }

    [Fact]
    public async Task ProvisioningRetriesWithIdenticalBodyAndKey()
    {
        var calls = new List<string>();
        using var http = new HttpClient(new Stub(async (request, cancellationToken) =>
        {
            Assert.Equal("https://console.hotkey.so/v1/browsers", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer test-key", request.Headers.Authorization!.ToString());
            Assert.Equal("provision-829", Assert.Single(request.Headers.GetValues("Idempotency-Key")));
            calls.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            if (calls.Count > 1)
                return Json(HttpStatusCode.Created, """{"id":"brw_example","external_id":"user_829","state":"asleep"}""");
            return Json(HttpStatusCode.TooManyRequests, """{"error":{"code":"rate_limited","retry_after":0}}""");
        }));

        var browser = await new HotkeyClient(http, "test-key").CreateBrowserAsync(
            new BrowserCreate(ExternalId: "user_829", TimeZone: "Europe/Paris"), "provision-829", TestContext.Current.CancellationToken);

        Assert.Equal("brw_example", browser.Id);
        Assert.Equal(2, calls.Count);
        Assert.Equal(calls[0], calls[1]);
        using var payload = JsonDocument.Parse(calls[0]);
        Assert.Equal("Europe/Paris", payload.RootElement.GetProperty("time_zone").GetString());
        Assert.False(payload.RootElement.TryGetProperty("name", out _));
    }

    [Fact]
    public async Task ExistingBrowserIsReusedByExternalId()
    {
        using var http = new HttpClient(new Stub((request, _) =>
        {
            if (request.Method == HttpMethod.Post)
                return Task.FromResult(Json(HttpStatusCode.Conflict, """{"error":{"code":"browser_exists","browser":"brw_example"}}"""));
            Assert.Equal("/v1/browsers/brw_example", request.RequestUri!.AbsolutePath);
            return Task.FromResult(Json(HttpStatusCode.OK, """{"id":"brw_example","external_id":"user_829"}"""));
        }));

        var browser = await new HotkeyClient(http, "test-key").GetOrCreateBrowserAsync(
            new BrowserCreate(ExternalId: "user_829"), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("user_829", browser.ExternalId);
    }

    [Fact]
    public async Task ProvisioningRejectsAConflictThatPointsToAnotherUser()
    {
        using var http = new HttpClient(new Stub((request, _) => Task.FromResult(request.Method == HttpMethod.Post
            ? Json(HttpStatusCode.Conflict, """{"error":{"code":"browser_exists","browser":"brw_example"}}""")
            : Json(HttpStatusCode.OK, """{"id":"brw_example","external_id":"another_user"}"""))));

        await Assert.ThrowsAsync<InvalidDataException>(() => new HotkeyClient(http, "test-key").GetOrCreateBrowserAsync(
            new BrowserCreate(ExternalId: "user_829"), cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EmbedCreationIsNeverReplayedAndExposesRetryAfter()
    {
        var calls = 0;
        using var http = new HttpClient(new Stub((request, _) =>
        {
            calls++;
            Assert.Equal("/v1/browsers/brw_example/embed", request.RequestUri!.AbsolutePath);
            Assert.False(request.Headers.Contains("Idempotency-Key"));
            var response = Json(HttpStatusCode.ServiceUnavailable, """{"error":{"code":"server_busy","retry_after":0}}""");
            response.Headers.Add("Request-Id", "req_example");
            return Task.FromResult(response);
        }));

        var error = await Assert.ThrowsAsync<HotkeyException>(() =>
            new HotkeyClient(http, "test-key").CreateEmbedAsync("brw_example", new EmbedCreate(), TestContext.Current.CancellationToken));
        Assert.Equal(1, calls);
        Assert.Equal("server_busy", error.Code);
        Assert.Equal("req_example", error.RequestId);
        Assert.Equal(TimeSpan.Zero, error.RetryAfter);
    }

    [Fact]
    public async Task BrowserPagingEscapesFiltersAndFollowsTheCursor()
    {
        var calls = 0;
        using var http = new HttpClient(new Stub((request, _) =>
        {
            calls++;
            var query = request.RequestUri!.Query;
            Assert.Contains("external_id=user%26one", query);
            if (calls == 1)
                return Task.FromResult(Json(HttpStatusCode.OK, """{"data":[{"id":"brw_one"}],"has_more":true,"next_cursor":"brw_one"}"""));
            Assert.Contains("starting_after=brw_one", query);
            return Task.FromResult(Json(HttpStatusCode.OK, """{"data":[{"id":"brw_two"}],"has_more":false}"""));
        }));
        var ids = new List<string>();
        await foreach (var browser in new HotkeyClient(http, "test-key").EnumerateBrowsersAsync(
            new BrowserFilter(ExternalId: "user&one"), TestContext.Current.CancellationToken))
            ids.Add(browser.Id);
        Assert.Equal(new[] { "brw_one", "brw_two" }, ids);
    }

    [Fact]
    public async Task DownloadStreamsIntoTheCallerOwnedDestination()
    {
        using var http = new HttpClient(new Stub((request, _) =>
        {
            Assert.Equal("/v1/downloads/dl_example/content", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([0, 128, 255]) });
        }));
        using var destination = new MemoryStream();
        await new HotkeyClient(http, "test-key").CopyDownloadToAsync("dl_example", destination, TestContext.Current.CancellationToken);
        Assert.True(destination.CanWrite);
        Assert.Equal(new byte[] { 0, 128, 255 }, destination.ToArray());
    }

    [Fact]
    public void WebhookVerifiesTheOriginalBytesBeforeParsing()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        const string secret = "whsec_test";
        const string body = """{ "id": "evt_42", "type": "ask.done", "created": "2026-11-28T12:00:00Z", "data": {"note":"terminé"} }""";
        var bytes = Encoding.UTF8.GetBytes(body);
        var signingInput = Encoding.UTF8.GetBytes($"1800000000.{body}");
        var signature = $"t=1800000000,v1={Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), signingInput)).ToLowerInvariant()}";
        Assert.Equal("evt_42", HotkeyWebhook.VerifyAndRead(bytes, signature, secret, now)?.Id);
        Assert.Null(HotkeyWebhook.VerifyAndRead(Encoding.UTF8.GetBytes(body + " "), signature, secret, now));
        Assert.Null(HotkeyWebhook.VerifyAndRead(bytes, signature, "wrong-secret", now));
        Assert.Null(HotkeyWebhook.VerifyAndRead(bytes, signature, secret, now.AddMinutes(6)));
        Assert.Null(HotkeyWebhook.VerifyAndRead(bytes, signature, secret, now.AddMinutes(-6)));
        Assert.Null(HotkeyWebhook.VerifyAndRead(bytes, signature + ",v1=invalid", secret, now));
    }

    [Fact]
    public async Task ClientRejectsControlCharactersInApiKeyAndIdempotencyKey()
    {
        using var http = new HttpClient(new Stub((_, _) => Task.FromResult(Json(HttpStatusCode.OK, "{}"))));
        Assert.Throws<ArgumentException>(() => new HotkeyClient(http, "bad\r\nX-Injected: 1"));
        Assert.Throws<ArgumentException>(() => new HotkeyClient(http, "bad key with spaces"));
        var client = new HotkeyClient(http, "valid-key");
        await Assert.ThrowsAsync<ArgumentException>(() => client.CreateBrowserAsync(new BrowserCreate(ExternalId: "u1"), "bad\nid", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OversizedErrorBodyIsDroppedSafelyWithoutBufferingUnboundedMemory()
    {
        var oversized = new string('x', 128 * 1024);
        using var http = new HttpClient(new Stub((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.BadGateway)
            {
                Content = new StringContent(oversized, Encoding.UTF8, "text/html")
            };
            response.Headers.Add("Request-Id", "req_big");
            return Task.FromResult(response);
        }));

        var error = await Assert.ThrowsAsync<HotkeyException>(() =>
            new HotkeyClient(http, "test-key").CreateEmbedAsync("brw_example", new EmbedCreate(), TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.BadGateway, error.StatusCode);
        Assert.Equal("req_big", error.RequestId);
        Assert.Null(error.Code);
    }

    [Fact]
    public async Task SourceGeneratedJsonSerializesCancelAskAndScopedAgentKeyCleanly()
    {
        var bodies = new List<string>();
        using var http = new HttpClient(new Stub(async (request, cancellationToken) =>
        {
            bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            if (request.RequestUri!.AbsolutePath.EndsWith("/cancel", StringComparison.Ordinal))
                return Json(HttpStatusCode.OK, """{"id":"ask_1","browser":{"id":"brw_1"},"status":"cancelled","note":"operator cancelled"}""");
            return Json(HttpStatusCode.Created, """{"id":"key_1","name":"worker-1","browser":"brw_1","secret":"hk_scoped_123"}""");
        }));

        var client = new HotkeyClient(http, "test-key");
        var ask = await client.CancelAskAsync("ask_1", "operator cancelled", "cancel-1", TestContext.Current.CancellationToken);
        var key = await client.CreateBrowserAgentKeyAsync("brw_1", "worker-1", "key-1", TestContext.Current.CancellationToken);

        Assert.Equal("cancelled", ask.Status);
        Assert.Equal("key_1", key.Id);
        Assert.Contains("\"note\":\"operator cancelled\"", bodies[0]);
        Assert.Contains("\"name\":\"worker-1\"", bodies[1]);
        Assert.Contains("\"browser\":\"brw_1\"", bodies[1]);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class Stub(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
