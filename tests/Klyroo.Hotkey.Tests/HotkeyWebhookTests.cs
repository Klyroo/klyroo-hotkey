using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Klyroo.Hotkey.Tests;

public sealed class HotkeyWebhookTests
{
    private const string Secret = "whsec_test";
    private const string Event = """{"id":"evt_1","type":"ask.done","created":"2026-11-28T12:00:00Z","browser":{"id":"brw_1"},"data":{"note":"terminé"}}""";
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string?, string, int, HotkeyWebhookFailure> Refused => new()
    {
        { null, Event, 0, HotkeyWebhookFailure.MissingSignature },
        { " ", Event, 0, HotkeyWebhookFailure.MissingSignature },
        { "v1=00", Event, 0, HotkeyWebhookFailure.MalformedSignature },
        { "t=abc,v1=" + new string('0', 64), Event, 0, HotkeyWebhookFailure.MalformedSignature },
        { "t=1,v1=" + new string('z', 64), Event, 0, HotkeyWebhookFailure.MalformedSignature },
        { "valid", Event, 301, HotkeyWebhookFailure.TimestampOutsideWindow },
        { "valid", Event, -301, HotkeyWebhookFailure.TimestampOutsideWindow },
        { "wrong secret", Event, 0, HotkeyWebhookFailure.SignatureMismatch },
        { "valid", "{not json", 0, HotkeyWebhookFailure.InvalidEvent },
        { "valid", "", 0, HotkeyWebhookFailure.InvalidEvent },
        { "valid", """{"id":"","type":"ask.done"}""", 0, HotkeyWebhookFailure.InvalidEvent },
        { "valid", Event + "{}", 0, HotkeyWebhookFailure.InvalidEvent }
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task ARefusedDeliveryHasTheSameReasonWhateverHoldsTheBody(string? header, string text, int clockOffset, HotkeyWebhookFailure expected)
    {
        var body = Encoding.UTF8.GetBytes(text);
        var signature = header switch { "valid" => Sign(body, Secret), "wrong secret" => Sign(body, "whsec_other"), _ => header };
        var now = Now.AddSeconds(clockOffset);

        Assert.False(HotkeyWebhook.TryVerifyAndRead(body, signature, Secret, out var delivery, out var failure, now));
        Assert.Null(delivery);
        Assert.Equal(expected, failure);
        Assert.False(HotkeyWebhook.TryVerifyAndRead(Segments(body, 7), signature, Secret, out delivery, out failure, now));
        Assert.Null(delivery);
        Assert.Equal(expected, failure);
        Assert.False(HotkeyWebhook.TryVerifyAndRead(Segments(body, 7), signature, ["whsec_older", Secret], out _, out failure, now));
        Assert.Equal(expected, failure);
        Assert.Null(HotkeyWebhook.VerifyAndRead(Segments(body, 7), signature, Secret, now));
        using var stream = new MemoryStream(body);
        Assert.Null(await HotkeyWebhook.VerifyAndReadAsync(stream, signature, Secret, now, cancellationToken: Token));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(10_000)]
    public async Task AnAuthenticDeliveryIsReadFromBytesSegmentsAndAStream(int segmentLength)
    {
        // Larger than the first buffer of the stream overload, so that it grows.
        var body = Encoding.UTF8.GetBytes(Event.Replace("terminé", "terminé" + new string('x', 20_000)) + "\n");
        var signature = Sign(body, Secret);
        string[] secrets = ["whsec_older", Secret];
        await using var stream = new ShortReads(body, segmentLength);
        await using var second = new ShortReads(body, segmentLength);

        Assert.True(HotkeyWebhook.TryVerifyAndRead(body, signature, Secret, out var fromBytes, out var failure, Now));
        Assert.Equal(HotkeyWebhookFailure.None, failure);
        Assert.True(HotkeyWebhook.TryVerifyAndRead(body, signature, secrets, out var withSecrets, out _, Now));
        Assert.True(HotkeyWebhook.TryVerifyAndRead(Segments(body, segmentLength), signature, secrets, out var fromSegments, out failure, Now));
        Assert.Equal(HotkeyWebhookFailure.None, failure);
        HotkeyEvent?[] deliveries =
        [
            fromBytes, withSecrets, fromSegments,
            HotkeyWebhook.VerifyAndRead(Segments(body, segmentLength), signature, Secret, Now),
            HotkeyWebhook.VerifyAndRead(Segments(body, segmentLength), signature, secrets, Now),
            await HotkeyWebhook.VerifyAndReadAsync(stream, signature, Secret, Now, cancellationToken: Token),
            await HotkeyWebhook.VerifyAndReadAsync(second, signature, secrets, Now, cancellationToken: Token)
        ];

        Assert.All(deliveries, delivery =>
        {
            Assert.Equal("evt_1", delivery?.Id);
            Assert.Equal("brw_1", delivery?.Browser?.Id);
            // The data must not point into a buffer that was given back.
            Assert.StartsWith("terminéxxx", delivery?.Data.GetProperty("note").GetString());
        });
    }

    [Fact]
    public async Task AStreamIsNotReadWhenTheHeaderIsAlreadyWrong()
    {
        await using var body = new ShortReads(Encoding.UTF8.GetBytes(Event), 10);
        var old = Sign(Encoding.UTF8.GetBytes(Event), Secret);

        Assert.Null(await HotkeyWebhook.VerifyAndReadAsync(body, null, Secret, Now, cancellationToken: Token));
        Assert.Null(await HotkeyWebhook.VerifyAndReadAsync(body, "t=1,v1=00", Secret, Now, cancellationToken: Token));
        Assert.Null(await HotkeyWebhook.VerifyAndReadAsync(body, old, Secret, Now.AddMinutes(6), cancellationToken: Token));

        Assert.Equal(0, body.Position);
    }

    [Fact]
    public async Task ABodyLargerThanTheMaximumIsRefusedWithoutReadingItToTheEnd()
    {
        var body = Encoding.UTF8.GetBytes(Event);
        var signature = Sign(body, Secret);
        await using var exact = new ShortReads(body, 10);
        await using var tooLarge = new ShortReads(body, 10);
        await using var huge = new ShortReads(new byte[1_000_000], 1000);

        Assert.NotNull(await HotkeyWebhook.VerifyAndReadAsync(exact, signature, Secret, Now, body.Length, Token));
        Assert.Null(await HotkeyWebhook.VerifyAndReadAsync(tooLarge, signature, Secret, Now, body.Length - 1, Token));
        Assert.Null(await HotkeyWebhook.VerifyAndReadAsync(huge, signature, Secret, Now, 5000, Token));

        Assert.InRange(huge.Position, 5001, 6000);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => HotkeyWebhook.VerifyAndReadAsync(huge, signature, Secret, Now, 0, Token));
    }

    [Fact]
    public void EveryOverloadRefusesBlankSecrets()
    {
        var body = Encoding.UTF8.GetBytes(Event);
        Assert.ThrowsAny<ArgumentException>(() => HotkeyWebhook.TryVerifyAndRead(body, "t=1", " ", out _, out _));
        Assert.ThrowsAny<ArgumentException>(() => HotkeyWebhook.TryVerifyAndRead(body, "t=1", ["a", " "], out _, out _));
        Assert.ThrowsAny<ArgumentException>(() => HotkeyWebhook.VerifyAndRead(new ReadOnlySequence<byte>(body), "t=1", " "));
        Assert.ThrowsAny<ArgumentException>(() => HotkeyWebhook.VerifyAndRead(new ReadOnlySequence<byte>(body), "t=1", Array.Empty<string>()));
        Assert.ThrowsAny<ArgumentException>(() => { _ = HotkeyWebhook.VerifyAndReadAsync(Stream.Null, "t=1", " ", cancellationToken: Token); });
        Assert.ThrowsAny<ArgumentException>(() => { _ = HotkeyWebhook.VerifyAndReadAsync(Stream.Null, "t=1", Array.Empty<string>(), cancellationToken: Token); });
    }

    [Fact]
    public void ThePublicJsonContextStoresAndReadsAnEvent()
    {
        var body = Encoding.UTF8.GetBytes(Event);
        var delivery = HotkeyWebhook.VerifyAndRead(body, Sign(body, Secret), Secret, Now)!;

        var stored = JsonSerializer.Serialize(delivery, HotkeyJsonContext.Default.HotkeyEvent);
        var read = JsonSerializer.Deserialize(stored, HotkeyJsonContext.Default.HotkeyEvent)!;

        Assert.Equal((delivery.Id, delivery.Type, delivery.Created, delivery.Browser), (read.Id, read.Type, read.Created, read.Browser));
        Assert.Equal("terminé", read.Data.GetProperty("note").GetString());
        Assert.Contains("\"external_id\":\"user_1\"", JsonSerializer.Serialize(new HotkeyBrowserRef("brw_1", null, "user_1"), HotkeyJsonContext.Default.HotkeyBrowserRef));
    }

    [Fact]
    public void ThePublicJsonContextCanServeTheOptionsOfAnApp()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = HotkeyJsonContext.Default };

        Assert.Equal("""{"id":"brw_1","name":null,"externalId":"user_1"}""", JsonSerializer.Serialize(new HotkeyBrowserRef("brw_1", null, "user_1"), options));
    }

    private static string Sign(byte[] body, string secret)
    {
        var timestamp = Now.ToUnixTimeSeconds();
        byte[] signed = [.. Encoding.ASCII.GetBytes($"{timestamp}."), .. body];
        return $"t={timestamp},v1={Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), signed))}";
    }

    private static ReadOnlySequence<byte> Segments(byte[] body, int length)
    {
        Segment? first = null, last = null;
        foreach (var chunk in body.Chunk(length))
        {
            last = new Segment(chunk, last);
            first ??= last;
        }
        return first is null ? default : new(first, 0, last!, last!.Memory.Length);
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(byte[] data, Segment? previous)
        {
            Memory = data;
            if (previous is null) return;
            RunningIndex = previous.RunningIndex + previous.Memory.Length;
            previous.Next = this;
        }
    }

    /// <summary>Gives at most a few bytes at a time, like a network stream.</summary>
    private sealed class ShortReads(byte[] data, int most) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(most, buffer.Length)], cancellationToken);
    }
}
