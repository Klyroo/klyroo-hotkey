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

    [Fact]
    public void WebhookAcceptsAHeaderWhenAnyOfItsV1SignaturesMatches()
    {
        var now = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        var ts = now.ToUnixTimeSeconds();
        var body = """{"id":"evt_rotated","type":"browser.ready"}"""u8;
        var oldSecretSignature = Sign(ts, body, "whsec_old");
        var newSecretSignature = Sign(ts, body, "whsec_new");
        var both = $"{oldSecretSignature},{newSecretSignature[newSecretSignature.IndexOf("v1=", StringComparison.Ordinal)..]}";

        Assert.Equal("evt_rotated", HotkeyWebhook.VerifyAndRead(body, both, "whsec_new", now)?.Id);
        Assert.Equal("evt_rotated", HotkeyWebhook.VerifyAndRead(body, both, "whsec_old", now)?.Id);
        Assert.Null(HotkeyWebhook.VerifyAndRead(body, both, "whsec_other", now));
        Assert.Null(HotkeyWebhook.VerifyAndRead(body, both + ",v1=0123", "whsec_new", now));
        Assert.Null(HotkeyWebhook.VerifyAndRead(body, both + ",v0=" + new string('0', 64), "whsec_new", now));
    }

    [Fact]
    public void WebhookAcceptsADeliverySignedWithAnyOfSeveralSecrets()
    {
        var now = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        var ts = now.ToUnixTimeSeconds();
        var body = """{"id":"evt_new","type":"browser.ready"}"""u8;
        var signature = Sign(ts, body, "whsec_new");
        string[] rotation = ["whsec_old", "whsec_new"];

        Assert.Equal("evt_new", HotkeyWebhook.VerifyAndRead(body, signature, rotation, now)?.Id);
        Assert.Equal("evt_new", HotkeyWebhook.VerifyAndRead(body, signature, new List<string> { "whsec_new" }, now)?.Id);
        Assert.Null(HotkeyWebhook.VerifyAndRead(body, signature, ["whsec_old", "whsec_older"], now));
        Assert.Null(HotkeyWebhook.VerifyAndRead(body, signature, rotation, now.AddMinutes(6)));
    }

    [Fact]
    public void WebhookRejectsAHeaderWhereNoSignatureMatchesAnySecret()
    {
        var now = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        var ts = now.ToUnixTimeSeconds();
        var body = """{"id":"evt_1","type":"browser.ready"}"""u8;
        var first = Sign(ts, body, "whsec_a");
        var second = Sign(ts, body, "whsec_b");
        var both = $"{first},{second[second.IndexOf("v1=", StringComparison.Ordinal)..]}";

        Assert.Null(HotkeyWebhook.VerifyAndRead(body, both, ["whsec_c", "whsec_d"], now));
        Assert.Null(HotkeyWebhook.VerifyAndRead(body, both, "whsec_c", now));
    }

    [Fact]
    public void WebhookExaminesAtMostEightSignatures()
    {
        var now = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        var ts = now.ToUnixTimeSeconds();
        var body = """{"id":"evt_1","type":"browser.ready"}"""u8;
        var valid = Sign(ts, body, "whsec_test");
        var validEntry = valid[valid.IndexOf(",v1=", StringComparison.Ordinal)..];
        var decoy = ",v1=" + new string('0', 64);

        Assert.NotNull(HotkeyWebhook.VerifyAndRead(body, $"t={ts}{string.Concat(Enumerable.Repeat(decoy, 7))}{validEntry}", "whsec_test", now));
        Assert.Null(HotkeyWebhook.VerifyAndRead(body, $"t={ts}{string.Concat(Enumerable.Repeat(decoy, 8))}{validEntry}", "whsec_test", now));
    }

    [Fact]
    public void WebhookRejectsAnEmptyOrBlankSecretList()
    {
        var body = """{"id":"evt_1","type":"browser.ready"}"""u8.ToArray();
        Assert.Throws<ArgumentNullException>(() => HotkeyWebhook.VerifyAndRead(body, "t=1", (IReadOnlyList<string>)null!));
        Assert.ThrowsAny<ArgumentException>(() => HotkeyWebhook.VerifyAndRead(body, "t=1", Array.Empty<string>()));
        Assert.ThrowsAny<ArgumentException>(() => HotkeyWebhook.VerifyAndRead(body, "t=1", ["whsec_test", " "]));
    }

    [Fact]
    public async Task JsonResponseIsRejectedFromItsContentLengthBeforeReading()
    {
        using var http = new HttpClient(new StubHandler((_, _) =>
        {
            var content = new StreamContent(new UnreadableStream());
            content.Headers.ContentLength = 17 * 1024 * 1024;
            content.Headers.ContentType = new("application/json");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }));
        var client = new HotkeyClient(http, "valid-key");

        Assert.Equal(16 * 1024 * 1024, client.MaxResponseBytes);
        await Assert.ThrowsAsync<InvalidDataException>(() => client.GetBrowserAsync("brw_1", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task JsonResponseWithoutContentLengthIsCutOffAtMaxResponseBytes()
    {
        var json = Encoding.UTF8.GetBytes($$"""{"id":"brw_1","name":"{{new string('a', 4096)}}"}""");
        using var http = new HttpClient(new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new UnseekableStream(json))
        })));
        var client = new HotkeyClient(http, "valid-key") { MaxResponseBytes = 1024 };

        await Assert.ThrowsAsync<InvalidDataException>(() => client.GetBrowserAsync("brw_1", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task JsonResponseUpToMaxResponseBytesIsRead()
    {
        var json = Encoding.UTF8.GetBytes("""{"id":"brw_1","name":"Ada"}""");
        using var http = new HttpClient(new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new UnseekableStream(json))
        })));
        var client = new HotkeyClient(http, "valid-key") { MaxResponseBytes = json.Length };

        var browser = await client.GetBrowserAsync("brw_1", TestContext.Current.CancellationToken);

        Assert.Equal("Ada", browser.Name);
        Assert.Throws<ArgumentOutOfRangeException>(() => client.MaxResponseBytes = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => client.MaxResponseBytes = -1);
    }

    [Fact]
    public async Task DownloadsAreNotLimitedByMaxResponseBytes()
    {
        var file = new byte[64 * 1024];
        for (var i = 0; i < file.Length; i++)
            file[i] = (byte)i;
        using var http = new HttpClient(new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new UnseekableStream(file))
        })));
        var client = new HotkeyClient(http, "valid-key") { MaxResponseBytes = 1024 };
        using var destination = new MemoryStream();

        await client.CopyDownloadToAsync("dl_1", destination, TestContext.Current.CancellationToken);

        Assert.Equal(file, destination.ToArray());
    }

    public static TheoryData<AskCreate> InvalidAskSettings =>
    [
        new AskCreate("brw_1", "Sign in", Tab: 1, Url: new Uri("https://example.com/")),
        new AskCreate("brw_1", "Sign in"),
        new AskCreate("brw_1", "Sign in", Tab: 0),
        new AskCreate("brw_1", "Sign in", Tab: -1),
        new AskCreate("brw_1", "Sign in", Url: new Uri("/login", UriKind.Relative)),
        new AskCreate("brw_1", "Sign in", Url: new Uri("ftp://example.com/login")),
        new AskCreate("brw_1", "Sign in", Url: new Uri("javascript:alert(1)")),
        new AskCreate("brw_1", "Sign in", Url: new Uri("https://user:pass@example.com/")),
        new AskCreate("brw_1", "Sign in", Url: new Uri("http://user@example.com/")),
        new AskCreate("brw_1", "   ", Tab: 1),
        new AskCreate("../brw", "Sign in", Tab: 1)
    ];

    [Theory]
    [MemberData(nameof(InvalidAskSettings))]
    public async Task CreateAskRejectsInvalidTargetsUrlsAndIdentifiers(AskCreate invalidSettings)
    {
        using var http = new HttpClient(new StubHandler((_, _) => throw new InvalidOperationException("Must not send")));
        var client = new HotkeyClient(http, "valid-key");

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.CreateAskAsync(invalidSettings, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1441)]
    public async Task CreateAskRejectsTimeoutMinutesOutOfRange(int timeoutMinutes)
    {
        using var http = new HttpClient(new StubHandler((_, _) => throw new InvalidOperationException("Must not send")));
        var client = new HotkeyClient(http, "valid-key");
        var settings = new AskCreate("brw_1", "Sign in", Tab: 1, TimeoutMinutes: timeoutMinutes);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            client.CreateAskAsync(settings, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CreateAskSendsValidTabAndUrlRequestsToAsksEndpoint()
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        using var http = new HttpClient(new StubHandler((request, _) =>
        {
            requests.Add((request.Method, request.RequestUri!.AbsolutePath));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent(
                    """{"id":"ask_1","browser":{"id":"brw_1"},"status":"waiting","tab":2}""",
                    Encoding.UTF8,
                    "application/json")
            });
        }));
        var client = new HotkeyClient(http, "valid-key");

        var byTab = await client.CreateAskAsync(
            new AskCreate("brw_1", "Solve captcha", Tab: 2, TimeoutMinutes: 1),
            cancellationToken: TestContext.Current.CancellationToken);
        var byUrl = await client.CreateAskAsync(
            new AskCreate("brw_1", "Sign in", Url: new Uri("https://example.com/login"), TimeoutMinutes: 1440),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("ask_1", byTab.Id);
        Assert.Equal("ask_1", byUrl.Id);
        Assert.Equal(
            [(HttpMethod.Post, "/v1/asks"), (HttpMethod.Post, "/v1/asks")],
            requests);
    }

    public static TheoryData<Uri> InvalidWebhookUrls =>
    [
        new Uri("http://example.com/hook"),
        new Uri("/hook", UriKind.Relative),
        new Uri("", UriKind.Relative),
        new Uri("https://user:pass@example.com/hook"),
        new Uri("https://example.com/hook#frag"),
        new Uri("ftp://example.com/hook")
    ];

    public static TheoryData<WebhookEndpointSettings> IncompleteWebhookCreateSettings =>
    [
        new WebhookEndpointSettings(Url: null, Events: ["ask.done"]),
        new WebhookEndpointSettings(Url: new Uri("   ", UriKind.Relative), Events: ["ask.done"]),
        new WebhookEndpointSettings(Url: new Uri("https://example.com/hook"), Events: []),
        new WebhookEndpointSettings(Url: new Uri("https://example.com/hook"), Events: null)
    ];

    [Theory]
    [MemberData(nameof(InvalidWebhookUrls))]
    public async Task CreateWebhookEndpointRejectsInvalidUrls(Uri badUrl)
    {
        using var http = new HttpClient(new StubHandler((_, _) => throw new InvalidOperationException("Must not send")));
        var client = new HotkeyClient(http, "valid-key");
        var settings = new WebhookEndpointSettings(badUrl, ["ask.done"]);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.CreateWebhookEndpointAsync(settings, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Theory]
    [MemberData(nameof(IncompleteWebhookCreateSettings))]
    public async Task CreateWebhookEndpointRejectsMissingUrlOrEmptyEvents(WebhookEndpointSettings invalidSettings)
    {
        using var http = new HttpClient(new StubHandler((_, _) => throw new InvalidOperationException("Must not send")));
        var client = new HotkeyClient(http, "valid-key");

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.CreateWebhookEndpointAsync(invalidSettings, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Theory]
    [MemberData(nameof(InvalidWebhookUrls))]
    public async Task UpdateWebhookEndpointRejectsInvalidUrls(Uri badUrl)
    {
        using var http = new HttpClient(new StubHandler((_, _) => throw new InvalidOperationException("Must not send")));
        var client = new HotkeyClient(http, "valid-key");
        var settings = new WebhookEndpointSettings(Url: badUrl);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.UpdateWebhookEndpointAsync("whe_1", settings, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task WebhookEndpointCreateAndUpdateSendValidRequests()
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        using var http = new HttpClient(new StubHandler((request, _) =>
        {
            requests.Add((request.Method, request.RequestUri!.AbsolutePath));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"id":"whe_1","url":"https://example.com/hook","events":["ask.done"]}""",
                    Encoding.UTF8,
                    "application/json")
            });
        }));
        var client = new HotkeyClient(http, "valid-key");

        var created = await client.CreateWebhookEndpointAsync(
            new WebhookEndpointSettings(new Uri("https://example.com/hook"), ["ask.done"]),
            cancellationToken: TestContext.Current.CancellationToken);
        var updatedUrl = await client.UpdateWebhookEndpointAsync(
            "whe_1",
            new WebhookEndpointSettings(Url: new Uri("https://example.com/hook-v2")),
            cancellationToken: TestContext.Current.CancellationToken);
        var updatedDescription = await client.UpdateWebhookEndpointAsync(
            "whe_1",
            new WebhookEndpointSettings(Description: "production"),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("whe_1", created.Id);
        Assert.Equal("whe_1", updatedUrl.Id);
        Assert.Equal("whe_1", updatedDescription.Id);
        Assert.Equal(
            [
                (HttpMethod.Post, "/v1/webhook_endpoints"),
                (HttpMethod.Patch, "/v1/webhook_endpoints/whe_1"),
                (HttpMethod.Patch, "/v1/webhook_endpoints/whe_1")
            ],
            requests);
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

    private sealed class UnseekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
    }

    private sealed class UnreadableStream : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count) => throw new InvalidOperationException("Must not read");
        public override int Read(Span<byte> buffer) => throw new InvalidOperationException("Must not read");
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => throw new InvalidOperationException("Must not read");
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Must not read");
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }
}
