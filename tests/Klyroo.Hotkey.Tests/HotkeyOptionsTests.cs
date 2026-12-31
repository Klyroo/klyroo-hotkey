using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Klyroo.Hotkey.Tests;

public sealed class HotkeyOptionsTests
{
    private const string Browser = """{"id":"brw_1","external_id":"user_1"}""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("https://gateway.example.com/hotkey/v1/", "https://gateway.example.com/hotkey/v1/browsers/brw_1")]
    [InlineData("https://gateway.example.com/hotkey/v1", "https://gateway.example.com/hotkey/v1/browsers/brw_1")]
    [InlineData("https://gateway.example.com", "https://gateway.example.com/browsers/brw_1")]
    [InlineData("http://localhost:5080/v1/", "http://localhost:5080/v1/browsers/brw_1")]
    [InlineData("http://127.0.0.1:5080/v1/", "http://127.0.0.1:5080/v1/browsers/brw_1")]
    [InlineData("http://[::1]:5080/v1/", "http://[::1]:5080/v1/browsers/brw_1")]
    public async Task RequestsGoToTheBaseAddress(string baseAddress, string expected)
    {
        string? sent = null;
        using var http = new HttpClient(new FakeHotkey(request =>
        {
            sent = request.RequestUri!.AbsoluteUri;
            return FakeHotkey.Json(Browser);
        }));
        var client = new HotkeyClient(http, "test-key", new HotkeyClientOptions { BaseAddress = new Uri(baseAddress) });

        await client.GetBrowserAsync("brw_1", Token);

        Assert.Equal(expected, sent);
    }

    [Theory]
    [InlineData("http://console.hotkey.so/v1/")]
    [InlineData("http://10.0.0.5/v1/")]
    [InlineData("http://localhost.example.com/v1/")]
    [InlineData("http://0.0.0.0/v1/")]
    public void TheKeyIsNotSentOverPlainHttpToAnotherMachineUnlessAsked(string baseAddress)
    {
        using var http = new HttpClient();
        var options = new HotkeyClientOptions { BaseAddress = new Uri(baseAddress) };

        var error = Assert.Throws<ArgumentException>(() => new HotkeyClient(http, "test-key", options));
        Assert.Contains("AllowInsecureBaseAddress", error.Message);

        options.AllowInsecureBaseAddress = true;
        _ = new HotkeyClient(http, "test-key", options);
    }

    [Theory]
    [InlineData("ftp://localhost/v1/")]
    [InlineData("file:///v1/")]
    [InlineData("https://user:pass@console.hotkey.so/v1/")]
    [InlineData("https://console.hotkey.so/v1/?key=1")]
    [InlineData("https://console.hotkey.so/v1/#top")]
    [InlineData("v1/")]
    public void AnAddressThatIsNotAnApiRootIsRefused(string baseAddress)
    {
        using var http = new HttpClient();
        var options = new HotkeyClientOptions { BaseAddress = new Uri(baseAddress, UriKind.RelativeOrAbsolute), AllowInsecureBaseAddress = true };

        Assert.Throws<ArgumentException>(() => new HotkeyClient(http, "test-key", options));
    }

    [Fact]
    public async Task AChangeOfTheOptionsAfterwardsDoesNotReachTheClient()
    {
        Uri? sent = null;
        using var http = new HttpClient(new FakeHotkey(request =>
        {
            sent = request.RequestUri;
            return FakeHotkey.Json(Browser);
        }));
        var options = new HotkeyClientOptions();
        var client = new HotkeyClient(http, "test-key", options);

        options.BaseAddress = new Uri("http://evil.example.com/");
        await client.GetBrowserAsync("brw_1", Token);

        Assert.Equal("https://console.hotkey.so/v1/browsers/brw_1", sent!.AbsoluteUri);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(5)]
    public async Task ReadsAndIdempotentWritesAreRetriedUpToTheMaximum(int maxRetries)
    {
        var (client, calls, time) = Failing(HttpStatusCode.ServiceUnavailable, new HotkeyClientOptions { MaxRetries = maxRetries });

        await Assert.ThrowsAsync<HotkeyException>(() => client.GetBrowserAsync("brw_1", Token));
        await Assert.ThrowsAsync<HotkeyException>(() => client.WakeBrowserAsync("brw_1", cancellationToken: Token));

        Assert.Equal(2 * (maxRetries + 1), calls.Count);
        Assert.Equal(2 * maxRetries, time.Delays.Count);
    }

    [Fact]
    public async Task DeletesAndEmbedsAreSentOnceWhateverTheMaximum()
    {
        var (client, calls, time) = Failing(HttpStatusCode.ServiceUnavailable, new HotkeyClientOptions { MaxRetries = 5 });

        await Assert.ThrowsAsync<HotkeyException>(() => client.CreateEmbedAsync("brw_1", new EmbedCreate(), Token));
        await Assert.ThrowsAsync<HotkeyException>(() => client.DeleteBrowserAsync("brw_1", Token));
        await Assert.ThrowsAsync<HotkeyException>(() => client.RevokeAgentKeyAsync("key_1", Token));

        Assert.Equal(3, calls.Count);
        Assert.Empty(time.Delays);
    }

    [Fact]
    public async Task DelaysGrowUpToTheMaximumWithARandomPart()
    {
        var (client, _, time) = Failing(HttpStatusCode.BadGateway, new HotkeyClientOptions { MaxRetries = 5, MaxRetryDelay = TimeSpan.FromSeconds(6) });
        double[] ceilings = [1, 2, 4, 6, 6];

        for (var i = 0; i < 20; i++)
            await Assert.ThrowsAsync<HotkeyException>(() => client.GetBrowserAsync("brw_1", Token));

        for (var i = 0; i < time.Delays.Count; i++)
            Assert.InRange(time.Delays[i].TotalSeconds, ceilings[i % 5] / 2 - 0.001, ceilings[i % 5]);
        Assert.True(time.Delays.Where((_, i) => i % 5 == 0).Distinct().Count() > 1, "The delays have no random part.");
    }

    [Fact]
    public async Task ALostConnectionIsRetriedSooner()
    {
        var calls = 0;
        var time = new InstantTime();
        using var http = new HttpClient(new FakeHotkey(_ => ++calls < 3
            ? throw new HttpRequestException(HttpRequestError.ConnectionError)
            : FakeHotkey.Json(Browser)));

        await new HotkeyClient(http, "test-key", new HotkeyClientOptions { TimeProvider = time }).GetBrowserAsync("brw_1", Token);

        Assert.Equal(2, time.Delays.Count);
        Assert.InRange(time.Delays[0].TotalMilliseconds, 124, 250);
        Assert.InRange(time.Delays[1].TotalMilliseconds, 249, 500);
    }

    [Fact]
    public async Task RetryAfterIsWaitedForExactlyAsSecondsOrAsADate()
    {
        var time = new InstantTime();
        RetryConditionHeaderValue[] headers = [new(TimeSpan.FromSeconds(12)), new(time.Now.AddSeconds(20))];
        var calls = 0;
        using var http = new HttpClient(new FakeHotkey(_ =>
        {
            if (calls == headers.Length) return FakeHotkey.Json(Browser);
            var response = FakeHotkey.Json("{}", HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = headers[calls++];
            return response;
        }));

        await new HotkeyClient(http, "test-key", new HotkeyClientOptions { TimeProvider = time }).GetBrowserAsync("brw_1", Token);

        Assert.Equal([TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(20)], time.Delays);
    }

    [Theory]
    [InlineData(30, 1)]
    [InlineData(60, 3)]
    public async Task ARetryAfterLongerThanTheMaximumIsLeftToTheCaller(int maxSeconds, int expectedCalls)
    {
        var (client, calls, _) = Failing(HttpStatusCode.TooManyRequests, new HotkeyClientOptions { MaxRetryDelay = TimeSpan.FromSeconds(maxSeconds) },
            """{"error":{"code":"rate_limited","retry_after":45}}""");

        var error = await Assert.ThrowsAsync<HotkeyException>(() => client.GetBrowserAsync("brw_1", Token));

        Assert.Equal(TimeSpan.FromSeconds(45), error.RetryAfter);
        Assert.Equal(expectedCalls, calls.Count);
    }

    [Fact]
    public async Task TheSizeLimitComesFromTheOptions()
    {
        using var http = new HttpClient(new FakeHotkey(_ => FakeHotkey.Json(Browser)));
        var client = new HotkeyClient(http, "test-key", new HotkeyClientOptions { MaxResponseBytes = 10 });

        Assert.Equal(10, client.MaxResponseBytes);
        await Assert.ThrowsAsync<InvalidDataException>(() => client.GetBrowserAsync("brw_1", Token));
    }

    [Fact]
    public void ValuesOutOfRangeAreRefused()
    {
        var options = new HotkeyClientOptions();
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaxRetries = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaxRetries = 11);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaxRetryDelay = TimeSpan.FromSeconds(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaxRetryDelay = TimeSpan.FromDays(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaxResponseBytes = 0);
        Assert.Throws<ArgumentNullException>(() => options.TimeProvider = null!);
    }

    [Fact]
    public async Task RegistrationAppliesTheSettingsAndResolvesTheInterface()
    {
        Uri? sent = null;
        var services = new ServiceCollection();
        services.AddSingleton(new Uri("https://gateway.example.com/v1/"));
        services.AddKlyrooHotkey(_ => "test-key", (provider, options) => options.BaseAddress = provider.GetRequiredService<Uri>())
            .ConfigurePrimaryHttpMessageHandler(() => new FakeHotkey(request =>
            {
                sent = request.RequestUri;
                return FakeHotkey.Json(Browser);
            }));
        using var provider = services.BuildServiceProvider();

        var client = Assert.IsType<HotkeyClient>(provider.GetRequiredService<IHotkeyClient>());
        await client.GetBrowserAsync("brw_1", Token);

        Assert.Equal("gateway.example.com", sent!.Host);
    }

    [Fact]
    public void ARegisteredTestDoubleOfTheInterfaceIsKept()
    {
        using var http = new HttpClient();
        var replacement = new HotkeyClient(http, "double");
        var services = new ServiceCollection();
        services.AddSingleton<IHotkeyClient>(replacement);
        services.AddKlyrooHotkey(_ => "test-key");
        using var provider = services.BuildServiceProvider();

        Assert.Same(replacement, provider.GetRequiredService<IHotkeyClient>());
    }

    [Fact]
    public void TheInterfaceHasEveryOperationOfTheClient()
    {
        static IEnumerable<string> Operations(Type type) => type.GetMethods()
            .Where(method => method.DeclaringType == type && !method.IsSpecialName)
            .Select(method => method.ToString()!).Order();

        Assert.Equal(Operations(typeof(HotkeyClient)), Operations(typeof(IHotkeyClient)));
    }

    private static (HotkeyClient Client, List<string> Calls, InstantTime Time) Failing(HttpStatusCode status, HotkeyClientOptions options, string body = "{}")
    {
        var calls = new List<string>();
        var time = new InstantTime();
        options.TimeProvider = time;
        var http = new HttpClient(new FakeHotkey(request =>
        {
            calls.Add(request.RequestUri!.AbsolutePath);
            return FakeHotkey.Json(body, status);
        }));
        return (new HotkeyClient(http, "test-key", options), calls, time);
    }
}
