using System.Net;
using Xunit;

namespace Klyroo.Hotkey.Tests;

public sealed class HotkeyPollingTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string, string, string> Lists => new()
    {
        { "tabs", "/v1/browsers/brw_1/tabs", """{"id":ID,"title":"Tab","state":"open"}""" },
        { "asks", "/v1/asks?browser=brw_1&status=done", """{"id":"ID","browser":{"id":"brw_1"},"status":"done"}""" },
        { "sign-ins", "/v1/browsers/brw_1/sign_ins", """{"id":"ID","site":"example.com"}""" },
        { "embeds", "/v1/browsers/brw_1/embeds", """{"id":"ID","browser":"brw_1","status":"active"}""" },
        { "downloads", "/v1/browsers/brw_1/downloads", """{"id":"ID","name":"a.pdf","state":"ready"}""" },
        { "events", "/v1/events?browser=brw_1&type=ask.done", """{"id":"ID","type":"ask.done"}""" },
        { "keys", "/v1/agent_keys?browser=brw_1", """{"id":"ID","name":"worker"}""" },
        { "endpoints", "/v1/webhook_endpoints", """{"id":"ID","url":"https://example.com/hook","events":["ask.done"]}""" }
    };

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task EveryListIsReadToItsEnd(string list, string expectedAddress, string item)
    {
        var addresses = new List<string>();
        using var http = new HttpClient(new FakeHotkey(request =>
        {
            addresses.Add(request.RequestUri!.PathAndQuery);
            var first = 2 * addresses.Count - 1;
            var items = $"{item.Replace("ID", $"{first}")},{item.Replace("ID", $"{first + 1}")}";
            return FakeHotkey.Json(addresses.Count < 3
                ? $$"""{"data":[{{items}}],"has_more":true,"next_cursor":"cursor_{{addresses.Count}}"}"""
                : $$"""{"data":[{{items}}],"has_more":false,"next_cursor":"cursor_3"}""");
        }));

        var ids = await ReadAsync(new HotkeyClient(http, "test-key"), list, Token);

        Assert.Equal(["1", "2", "3", "4", "5", "6"], ids);
        var page = $"{expectedAddress}{(expectedAddress.Contains('?') ? '&' : '?')}limit=100";
        Assert.Equal([page, $"{page}&starting_after=cursor_1", $"{page}&starting_after=cursor_2"], addresses);
    }

    [Theory]
    [InlineData("tabs")]
    [InlineData("sign-ins")]
    [InlineData("embeds")]
    [InlineData("downloads")]
    public void AnInvalidIdIsRefusedBeforeTheEnumerationStarts(string list)
    {
        using var http = new HttpClient(new FakeHotkey(_ => throw new InvalidOperationException("Must not send")));

        // Not awaited: the call itself throws.
        Assert.Throws<ArgumentException>(() => { _ = ReadAsync(new HotkeyClient(http, "test-key"), list, Token, "../admin"); });
    }

    [Fact]
    public async Task ACursorThatDoesNotAdvanceEndsTheEnumerationWithAnError()
    {
        var calls = 0;
        using var http = new HttpClient(new FakeHotkey(_ =>
        {
            calls++;
            return FakeHotkey.Json("""{"data":[],"has_more":true,"next_cursor":"same"}""");
        }));

        await Assert.ThrowsAsync<InvalidDataException>(() => ReadAsync(new HotkeyClient(http, "test-key"), "keys", Token));

        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task EventsAreReadFromTheLastOneHandled()
    {
        string? query = null;
        using var http = new HttpClient(new FakeHotkey(request =>
        {
            query = request.RequestUri!.Query;
            return FakeHotkey.Json("""{"data":[{"id":"evt_8","type":"ask.done"}],"has_more":false,"next_cursor":"evt_8"}""");
        }));

        var ids = new List<string>();
        await foreach (var item in new HotkeyClient(http, "test-key").EnumerateEventsAsync(after: "evt_7", cancellationToken: Token)) ids.Add(item.Id);

        Assert.Equal(["evt_8"], ids);
        Assert.Equal("?limit=100&starting_after=evt_7", query);
    }

    [Fact]
    public async Task ATokenGivenToTheEnumerationStopsIt()
    {
        using var cancellation = new CancellationTokenSource();
        using var http = new HttpClient(new FakeHotkey(_ => FakeHotkey.Json($$"""{"data":[{"id":"key_1","name":"a"}],"has_more":true,"next_cursor":"{{Guid.NewGuid()}}"}""")));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in new HotkeyClient(http, "test-key").EnumerateAgentKeysAsync(cancellationToken: Token).WithCancellation(cancellation.Token))
                await cancellation.CancelAsync();
        });
    }

    [Theory]
    [InlineData("pending", "done")]
    [InlineData("pending", "cancelled")]
    [InlineData("pending", "expired")]
    [InlineData("pending", "tab_closed")]
    [InlineData("waiting", "done")]
    public async Task WaitForAskReadsTheAskUntilItEnds(string open, string ended)
    {
        var (client, calls, time) = Asks(call => call < 3 ? open : ended);

        var ask = await client.WaitForAskAsync("ask_1", cancellationToken: Token);

        Assert.Equal(ended, ask.Status);
        Assert.Equal(["/v1/asks/ask_1", "/v1/asks/ask_1", "/v1/asks/ask_1"], calls);
        Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2)], time.Delays);
    }

    [Fact]
    public async Task WaitForAskReturnsAtOnceWhenTheAskHasEndedAndUsesTheInterval()
    {
        var (client, calls, time) = Asks(_ => "done");
        await client.WaitForAskAsync("ask_1", cancellationToken: Token);
        Assert.Single(calls);
        Assert.Empty(time.Delays);

        (client, _, time) = Asks(call => call == 1 ? "pending" : "done");
        await client.WaitForAskAsync("ask_1", TimeSpan.FromSeconds(30), Token);
        Assert.Equal([TimeSpan.FromSeconds(30)], time.Delays);
    }

    [Fact]
    public async Task WaitForAskStopsOnCancellationAndOnAnError()
    {
        using var cancellation = new CancellationTokenSource();
        var (client, _, _) = Asks(call =>
        {
            if (call == 2) cancellation.Cancel();
            return "pending";
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.WaitForAskAsync("ask_1", cancellationToken: cancellation.Token));

        using var http = new HttpClient(new FakeHotkey(_ => FakeHotkey.Json("""{"error":{"code":"not_found"}}""", HttpStatusCode.NotFound)));
        await Assert.ThrowsAsync<HotkeyException>(() => new HotkeyClient(http, "test-key").WaitForAskAsync("ask_1", cancellationToken: Token));
    }

    [Fact]
    public async Task WaitForAskRefusesAnIntervalThatWouldFloodTheApi()
    {
        var (client, calls, _) = Asks(_ => "pending");

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.WaitForAskAsync("ask_1", TimeSpan.FromMilliseconds(999), Token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.WaitForAskAsync("ask_1", TimeSpan.FromDays(2), Token));

        Assert.Empty(calls);
    }

    private static (HotkeyClient Client, List<string> Calls, InstantTime Time) Asks(Func<int, string> status)
    {
        var calls = new List<string>();
        var time = new InstantTime();
        var http = new HttpClient(new FakeHotkey(request =>
        {
            calls.Add(request.RequestUri!.AbsolutePath);
            return FakeHotkey.Json($$"""{"id":"ask_1","browser":{"id":"brw_1"},"status":"{{status(calls.Count)}}"}""");
        }));
        return (new HotkeyClient(http, "test-key", new HotkeyClientOptions { TimeProvider = time }), calls, time);
    }

    private static Task<List<string>> ReadAsync(HotkeyClient client, string list, CancellationToken cancellationToken, string browserId = "brw_1")
    {
        return list switch
        {
            "tabs" => Collect(client.EnumerateTabsAsync(browserId, cancellationToken), tab => $"{tab.Id}"),
            "asks" => Collect(client.EnumerateAsksAsync(browserId, "done", cancellationToken), ask => ask.Id),
            "sign-ins" => Collect(client.EnumerateSignInsAsync(browserId, cancellationToken), signIn => signIn.Id),
            "embeds" => Collect(client.EnumerateEmbedsAsync(browserId, cancellationToken), embed => embed.Id),
            "downloads" => Collect(client.EnumerateDownloadsAsync(browserId, cancellationToken), download => download.Id),
            "events" => Collect(client.EnumerateEventsAsync(browserId, "ask.done", cancellationToken: cancellationToken), item => item.Id),
            "keys" => Collect(client.EnumerateAgentKeysAsync(browserId, cancellationToken), key => key.Id),
            _ => Collect(client.EnumerateWebhookEndpointsAsync(cancellationToken), endpoint => endpoint.Id)
        };

        static async Task<List<string>> Collect<T>(IAsyncEnumerable<T> items, Func<T, string> id)
        {
            var ids = new List<string>();
            await foreach (var item in items) ids.Add(id(item));
            return ids;
        }
    }
}
