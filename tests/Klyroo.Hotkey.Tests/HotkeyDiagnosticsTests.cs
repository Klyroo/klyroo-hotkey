using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Klyroo.Hotkey.Tests;

/// <summary>Listeners are global to the process, so these tests run alone.</summary>
[CollectionDefinition(nameof(HotkeyDiagnosticsTests), DisableParallelization = true)]
public sealed class DiagnosticsCollection;

[Collection(nameof(HotkeyDiagnosticsTests))]
public sealed class HotkeyDiagnosticsTests
{
    private const string Browser = """{"id":"brw_1","external_id":"user_1"}""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ASuccessfulOperationIsTracedMeasuredAndLogged()
    {
        using var recorder = new Recorder();
        using var http = new HttpClient(new FakeHotkey(_ => FakeHotkey.Json(Browser)));

        await Client(http, recorder).GetBrowserAsync("brw_1", Token);

        var activity = Assert.Single(recorder.Activities);
        Assert.Equal("Hotkey GetBrowser", activity.DisplayName);
        Assert.Equal("GetBrowser", activity.GetTagItem("hotkey.operation"));
        Assert.Equal(200, activity.GetTagItem("http.response.status_code"));
        Assert.Equal(ActivityStatusCode.Unset, activity.Status);
        var duration = Assert.Single(recorder.Measurements);
        Assert.Equal("hotkey.client.operation.duration", duration.Name);
        Assert.True(duration.Value > 0);
        Assert.Equal("GetBrowser", duration.Tags["hotkey.operation"]);
        Assert.Equal(LogLevel.Debug, Assert.Single(recorder.Logs).Level);
    }

    [Fact]
    public async Task RetriesAndTheFinalFailureAreReported()
    {
        using var recorder = new Recorder();
        using var http = new HttpClient(new FakeHotkey(_ =>
        {
            var response = FakeHotkey.Json("""{"error":{"code":"server_busy","retry_after":3}}""", HttpStatusCode.ServiceUnavailable);
            response.Headers.Add("Request-Id", "req_42");
            return response;
        }));

        await Assert.ThrowsAsync<HotkeyException>(() => Client(http, recorder).ListAsksAsync(cancellationToken: Token));

        var activity = Assert.Single(recorder.Activities);
        Assert.Equal("ListAsks", activity.GetTagItem("hotkey.operation"));
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        Assert.Equal("503", activity.GetTagItem("error.type"));
        Assert.Equal("server_busy", activity.GetTagItem("hotkey.error_code"));
        Assert.Equal("req_42", activity.GetTagItem("hotkey.request_id"));
        Assert.Equal(2, activity.GetTagItem("http.request.resend_count"));
        Assert.Equal(2, recorder.Measurements.Count(measurement => measurement.Name == "hotkey.client.retries"));
        Assert.Equal("503", recorder.Measurements.Single(measurement => measurement.Name == "hotkey.client.operation.duration").Tags["error.type"]);
        Assert.Equal([LogLevel.Information, LogLevel.Information, LogLevel.Warning], recorder.Logs.Select(log => log.Level));
        Assert.Contains("Retry 1 of 2 in 3000 ms", recorder.Logs[0].Text);
        Assert.Contains("req_42", recorder.Logs[2].Text);
    }

    [Fact]
    public async Task TheConflictThatProvisioningHandlesIsNotAWarning()
    {
        using var recorder = new Recorder();
        using var http = new HttpClient(new FakeHotkey(request => request.Method == HttpMethod.Post
            ? FakeHotkey.Json("""{"error":{"code":"browser_exists","browser":"brw_1"}}""", HttpStatusCode.Conflict)
            : FakeHotkey.Json(Browser)));

        await Client(http, recorder).GetOrCreateBrowserAsync(new BrowserCreate(ExternalId: "user_1"), cancellationToken: Token);

        Assert.Equal(["Hotkey CreateBrowser", "Hotkey GetBrowser"], recorder.Activities.Select(activity => activity.DisplayName));
        Assert.All(recorder.Logs, log => Assert.Equal(LogLevel.Debug, log.Level));
    }

    [Fact]
    public async Task NoActivityStartsWhenNobodyListens()
    {
        Activity? during = null;
        using var http = new HttpClient(new FakeHotkey(_ =>
        {
            during = Activity.Current;
            return FakeHotkey.Json(Browser);
        }));
        var client = new HotkeyClient(http, "test-key");
        await client.GetBrowserAsync("brw_1", Token);
        Assert.Null(during);

        using var recorder = new Recorder();
        await client.GetBrowserAsync("brw_1", Token);
        Assert.Equal(HotkeyDiagnostics.ActivitySourceName, during?.Source.Name);
    }

    /// <summary>Every value given to the client or sent by Hotkey contains the word LEAK. None may reach a trace, a metric or a log.</summary>
    [Theory]
    [InlineData("success")]
    [InlineData("refused")]
    [InlineData("invalid json")]
    [InlineData("lost connection")]
    public async Task NoSecretContentOrPersonalDataIsRecorded(string answer)
    {
        using var recorder = new Recorder();
        using var http = new HttpClient(new FakeHotkey(request => answer switch
        {
            "success" => FakeHotkey.Json(Success(request)),
            "refused" => Refused(),
            "invalid json" => FakeHotkey.Json("""{"id":"LEAK","metadata":{"LEAK@example.com":[1]},"data":{"LEAK":1},"browser":["LEAK"],"embed_origins":"LEAK","events":"LEAK","origins":"LEAK","deleted":"LEAK","size_bytes":"LEAK"}"""),
            _ => throw new HttpRequestException(HttpRequestError.ConnectionError, "LEAK.example.com refused the connection")
        }));
        var client = Client(http, recorder, "hk_LEAK");
        var url = new Uri("https://LEAK.example.com/LEAK?token=LEAK");
        using var destination = new MemoryStream();
        var folder = Directory.CreateTempSubdirectory("klyroo-LEAK-");
        Func<Task>[] operations =
        [
            () => client.GetAccountAsync(Token),
            () => client.UpdateWorkspaceAsync(new WorkspaceUpdate(EmbedOrigins: ["https://LEAK.example.com"]), "LEAK", Token),
            () => client.ListBrowsersAsync(new BrowserFilter("LEAK", "LEAK", "LEAK", new Dictionary<string, string> { ["LEAK"] = "LEAK" }), after: "LEAK", cancellationToken: Token),
            () => client.GetBrowserAsync("brw_LEAK", Token),
            () => client.GetOrCreateBrowserAsync(new BrowserCreate("LEAK", "LEAK", Metadata: new Dictionary<string, string> { ["LEAK"] = "LEAK" }), "LEAK", Token),
            () => client.DeleteBrowserAsync("brw_LEAK", Token),
            () => client.CreateAskAsync(new AskCreate("brw_LEAK", "LEAK", Url: url, ReturnUrl: url), "LEAK", Token),
            () => client.CancelAskAsync("ask_LEAK", "LEAK", "LEAK", Token),
            () => client.ForgetSignInAsync("brw_LEAK", "LEAK", Token),
            () => client.ListSignInsAsync("brw_LEAK", cancellationToken: Token),
            () => client.CreateEmbedAsync("brw_LEAK", new EmbedCreate(["https://LEAK.example.com"], ["LEAK"]), Token),
            () => client.CopyDownloadToAsync("dl_LEAK", destination, Token),
            () => client.DownloadToFileAsync("dl_LEAK", Path.Combine(folder.FullName, "LEAK"), overwrite: true, Token),
            async () => await (await client.OpenDownloadStreamAsync("dl_LEAK", Token)).DisposeAsync(),
            () => client.ListEventsAsync("brw_LEAK", "LEAK", cancellationToken: Token),
            () => client.CopyUsageCsvToAsync(destination, browserId: "brw_LEAK", externalId: "LEAK", cancellationToken: Token),
            () => client.CreateBrowserAgentKeyAsync("brw_LEAK", "LEAK", "LEAK", Token),
            () => client.CreateWebhookEndpointAsync(new WebhookEndpointSettings(url, ["LEAK"], "LEAK"), "LEAK", Token)
        ];

        try
        {
            foreach (var operation in operations)
            {
                var error = await Record.ExceptionAsync(operation);
                if (answer == "success") Assert.Null(error);
                if (answer is "refused") Assert.IsType<HotkeyException>(error);
                if (answer is "lost connection") Assert.IsType<HttpRequestException>(error);
            }
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        Assert.True(recorder.Activities.Count >= operations.Length);
        Assert.True(recorder.Measurements.Count >= operations.Length);
        Assert.True(recorder.Logs.Count >= operations.Length);
        Assert.Contains(recorder.Everything(), text => text.Contains("CreateAsk", StringComparison.Ordinal));
        Assert.DoesNotContain(recorder.Everything(), text => text.Contains("LEAK", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task TheLogsOfARegisteredClientHoldNoKeyNorQuery()
    {
        using var recorder = new Recorder();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(recorder));
        services.AddKlyrooHotkey(_ => "hk_LEAK").ConfigurePrimaryHttpMessageHandler(() => new FakeHotkey(_ => FakeHotkey.Json("""{"data":[],"has_more":false}""")));
        using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IHotkeyClient>().ListBrowsersAsync(new BrowserFilter(ExternalId: "LEAK"), cancellationToken: Token);

        Assert.Contains(recorder.Logs, log => log.Text.Contains("Hotkey ListBrowsers succeeded", StringComparison.Ordinal));
        Assert.DoesNotContain(recorder.Everything(), text => text.Contains("LEAK", StringComparison.OrdinalIgnoreCase));
    }

    private static HotkeyClient Client(HttpClient http, Recorder recorder, string apiKey = "test-key") =>
        new(http, apiKey, new HotkeyClientOptions { TimeProvider = new InstantTime() }, new Logger<HotkeyClient>(recorder));

    private static HttpResponseMessage Refused()
    {
        var response = FakeHotkey.Json("""{"error":{"code":"LEAK@example.com","message":"LEAK","request_id":"LEAK of a person","browser":"brw_LEAK"}}""", HttpStatusCode.BadRequest);
        response.Headers.Add("X-Leak", "LEAK");
        return response;
    }

    private static string Success(HttpRequestMessage request)
    {
        const string browser = """{"id":"brw_LEAK","name":"LEAK","external_id":"LEAK"}""";
        const string workspace = """{"id":"LEAK","name":"LEAK","embed_origins":["LEAK"]}""";
        var segments = request.RequestUri!.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)[1..];
        return (request.Method.Method, segments) switch
        {
            ("GET", ["account"]) => $$"""{"id":"LEAK","name":"LEAK","workspace":{{workspace}}}""",
            (_, ["workspace"]) => workspace,
            ("GET", ["browsers"] or ["events"] or [_, _, "sign_ins"]) => """{"data":[],"has_more":true,"next_cursor":"LEAK"}""",
            (_, ["asks", ..]) => $$"""{"id":"ask_LEAK","browser":{{browser}},"status":"pending","reason":"LEAK","link":"https://LEAK.example.com/LEAK","note":"LEAK"}""",
            (_, [_, _, "embed"]) => """{"id":"LEAK","browser":"brw_LEAK","status":"LEAK","url":"https://LEAK.example.com","token":"LEAK"}""",
            (_, ["agent_keys"]) => """{"id":"LEAK","name":"LEAK","secret":"LEAK"}""",
            (_, ["webhook_endpoints"]) => """{"id":"LEAK","url":"https://LEAK.example.com","events":["LEAK"],"secret":"LEAK"}""",
            _ => browser
        };
    }

    /// <summary>Records every trace, measurement and log of the client.</summary>
    private sealed class Recorder : ILoggerFactory, ILoggerProvider, ILogger
    {
        private readonly ActivityListener _activities;
        private readonly MeterListener _meters = new();

        public Recorder()
        {
            _activities = new ActivityListener
            {
                ShouldListenTo = source => source.Name == HotkeyDiagnostics.ActivitySourceName,
                Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = Activities.Add
            };
            ActivitySource.AddActivityListener(_activities);
            _meters.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == HotkeyDiagnostics.MeterName) listener.EnableMeasurementEvents(instrument);
            };
            _meters.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Measurements.Add(new(instrument.Name, value, tags.ToArray().ToDictionary())));
            _meters.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Measurements.Add(new(instrument.Name, value, tags.ToArray().ToDictionary())));
            _meters.Start();
        }

        public List<Activity> Activities { get; } = [];

        public List<(string Name, double Value, Dictionary<string, object?> Tags)> Measurements { get; } = [];

        public List<(LogLevel Level, string Text)> Logs { get; } = [];

        public IEnumerable<string> Everything() =>
        [
            .. Activities.Select(activity => $"{activity.DisplayName} {activity.StatusDescription} {JsonSerializer.Serialize(activity.TagObjects)} {JsonSerializer.Serialize(activity.Events)} {JsonSerializer.Serialize(activity.Baggage)}"),
            .. Measurements.Select(measurement => $"{measurement.Name} {JsonSerializer.Serialize(measurement.Tags)}"),
            .. Logs.Select(log => log.Text)
        ];

        public void Dispose()
        {
            _activities.Dispose();
            _meters.Dispose();
        }

        public ILogger CreateLogger(string categoryName) => this;

        public void AddProvider(ILoggerProvider provider) => throw new NotSupportedException();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            Logs.Add((LogLevel.None, $"scope {state}"));
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var values = state is IEnumerable<KeyValuePair<string, object?>> pairs ? string.Join(", ", pairs) : "";
            Logs.Add((logLevel, $"{formatter(state, exception)} {values} {exception}"));
        }
    }
}
