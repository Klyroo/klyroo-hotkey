using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Klyroo.Hotkey;

/// <summary>Why a webhook delivery was refused by <c>HotkeyWebhook.TryVerifyAndRead</c>.</summary>
/// <remarks>For your logs and metrics. Answer the sender the same way whatever the reason, so that a forger learns nothing from it.</remarks>
public enum HotkeyWebhookFailure
{
    /// <summary>The delivery is authentic: nothing failed.</summary>
    None,

    /// <summary>The <c>Hotkey-Signature</c> header is missing or blank.</summary>
    MissingSignature,

    /// <summary>The header is not a timestamp followed by one to eight <c>v1</c> signatures.</summary>
    MalformedSignature,

    /// <summary>The timestamp is more than 5 minutes away from the current time: an old delivery sent again, or a clock that is wrong.</summary>
    TimestampOutsideWindow,

    /// <summary>No signature matches: the secret is not the one of the endpoint, or the body is not the exact bytes that were signed.</summary>
    SignatureMismatch,

    /// <summary>The signature is right, but the body is not an event with an ID and a type.</summary>
    InvalidEvent
}

/// <summary>Verifies signed Hotkey webhook deliveries before their JSON is parsed.</summary>
public static class HotkeyWebhook
{
    // ",v1=" followed by 64 hexadecimal characters.
    private const int SignatureEntryLength = 68;

    // A longer header is rejected before any hashing, so a hostile header cannot cost much.
    private const int MaxSignatures = 8;

    /// <summary>Authenticates the raw body before parsing. Use the verified event ID to deduplicate deliveries.</summary>
    /// <param name="rawBody">The exact bytes of the request body, before any JSON parsing.</param>
    /// <param name="signature">The value of the <c>Hotkey-Signature</c> header: <c>t=&lt;unix seconds&gt;</c> followed by one to eight <c>,v1=&lt;64 hex characters&gt;</c> entries.</param>
    /// <param name="secret">The signing secret of the webhook endpoint (not the API key).</param>
    /// <param name="now">The current time, to check the timestamp against. When null, <see cref="DateTimeOffset.UtcNow"/> is used.</param>
    /// <returns>
    /// The event, or null if the header is missing or malformed, the timestamp is more than 5 minutes away from <paramref name="now"/>,
    /// no <c>v1</c> signature matches, or the body is not an event with a non-empty ID and type.
    /// </returns>
    /// <remarks>
    /// The HMAC-SHA256 of <c>"&lt;timestamp&gt;." + rawBody</c> is compared in constant time with every <c>v1</c> entry; one match is enough.
    /// A header with more than eight entries, or any entry that is not <c>v1</c> with 64 hexadecimal characters, is rejected before hashing.
    /// The secret bytes are zeroed after use. A delivery can be sent more than once: deduplicate on <see cref="HotkeyEvent.Id"/>.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="secret"/> is null, empty or white space.</exception>
    public static HotkeyEvent? VerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, string secret, DateTimeOffset? now = null)
    {
        TryVerifyAndRead(rawBody, signature, secret, out var delivery, out _, now);
        return delivery;
    }

    /// <summary>Authenticates the raw body with any of several secrets before parsing, for example the old and the new secret during a rotation.</summary>
    /// <param name="rawBody">The exact bytes of the request body, before any JSON parsing.</param>
    /// <param name="signature">The value of the <c>Hotkey-Signature</c> header: <c>t=&lt;unix seconds&gt;</c> followed by one to eight <c>,v1=&lt;64 hex characters&gt;</c> entries.</param>
    /// <param name="secrets">The signing secrets to accept. Each one is tried against every <c>v1</c> entry.</param>
    /// <param name="now">The current time, to check the timestamp against. When null, <see cref="DateTimeOffset.UtcNow"/> is used.</param>
    /// <returns>
    /// The event, or null if the header is missing or malformed, the timestamp is more than 5 minutes away from <paramref name="now"/>,
    /// no <c>v1</c> signature matches, or the body is not an event with a non-empty ID and type.
    /// </returns>
    /// <remarks>
    /// The HMAC-SHA256 of <c>"&lt;timestamp&gt;." + rawBody</c> is compared in constant time with every <c>v1</c> entry; one match is enough.
    /// A header with more than eight entries, or any entry that is not <c>v1</c> with 64 hexadecimal characters, is rejected before hashing.
    /// The secret bytes are zeroed after use. A delivery can be sent more than once: deduplicate on <see cref="HotkeyEvent.Id"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="secrets"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="secrets"/> is empty, or one of its secrets is null, empty or white space.</exception>
    public static HotkeyEvent? VerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, IReadOnlyList<string> secrets, DateTimeOffset? now = null)
    {
        TryVerifyAndRead(rawBody, signature, secrets, out var delivery, out _, now);
        return delivery;
    }

    /// <summary>Authenticates a raw body held in several segments before parsing, without copying it into one array.</summary>
    /// <param name="rawBody">The exact bytes of the request body, in one or more segments, such as the buffer of a <c>PipeReader</c>.</param>
    /// <param name="signature">The value of the <c>Hotkey-Signature</c> header: <c>t=&lt;unix seconds&gt;</c> followed by one to eight <c>,v1=&lt;64 hex characters&gt;</c> entries.</param>
    /// <param name="secret">The signing secret of the webhook endpoint (not the API key).</param>
    /// <param name="now">The current time, to check the timestamp against. When null, <see cref="DateTimeOffset.UtcNow"/> is used.</param>
    /// <returns>The event, or null for the same reasons as the overload that takes a span.</returns>
    /// <remarks>The checks are those of the overload that takes a span. A delivery can be sent more than once: deduplicate on <see cref="HotkeyEvent.Id"/>.</remarks>
    /// <exception cref="ArgumentException"><paramref name="secret"/> is null, empty or white space.</exception>
    public static HotkeyEvent? VerifyAndRead(ReadOnlySequence<byte> rawBody, string? signature, string secret, DateTimeOffset? now = null)
    {
        TryVerifyAndRead(rawBody, signature, secret, out var delivery, out _, now);
        return delivery;
    }

    /// <summary>Authenticates a raw body held in several segments with any of several secrets before parsing, without copying it into one array.</summary>
    /// <param name="rawBody">The exact bytes of the request body, in one or more segments, such as the buffer of a <c>PipeReader</c>.</param>
    /// <param name="signature">The value of the <c>Hotkey-Signature</c> header: <c>t=&lt;unix seconds&gt;</c> followed by one to eight <c>,v1=&lt;64 hex characters&gt;</c> entries.</param>
    /// <param name="secrets">The signing secrets to accept. Each one is tried against every <c>v1</c> entry.</param>
    /// <param name="now">The current time, to check the timestamp against. When null, <see cref="DateTimeOffset.UtcNow"/> is used.</param>
    /// <returns>The event, or null for the same reasons as the overload that takes a span.</returns>
    /// <remarks>The checks are those of the overload that takes a span. A delivery can be sent more than once: deduplicate on <see cref="HotkeyEvent.Id"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="secrets"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="secrets"/> is empty, or one of its secrets is null, empty or white space.</exception>
    public static HotkeyEvent? VerifyAndRead(ReadOnlySequence<byte> rawBody, string? signature, IReadOnlyList<string> secrets, DateTimeOffset? now = null)
    {
        TryVerifyAndRead(rawBody, signature, secrets, out var delivery, out _, now);
        return delivery;
    }

    /// <summary>Reads a request body to its end, then authenticates it before parsing.</summary>
    /// <param name="body">The request body, not read yet. It is not closed.</param>
    /// <param name="signature">The value of the <c>Hotkey-Signature</c> header: <c>t=&lt;unix seconds&gt;</c> followed by one to eight <c>,v1=&lt;64 hex characters&gt;</c> entries.</param>
    /// <param name="secret">The signing secret of the webhook endpoint (not the API key).</param>
    /// <param name="now">The current time, to check the timestamp against. When null, <see cref="DateTimeOffset.UtcNow"/> at the start of the call is used.</param>
    /// <param name="maxBodyBytes">The largest body to accept, in bytes. The default is 1 MiB.</param>
    /// <param name="cancellationToken">Cancels the reading of the body.</param>
    /// <returns>The event, or null if the body is larger than <paramref name="maxBodyBytes"/> or for the same reasons as the overload that takes a span.</returns>
    /// <remarks>A missing or malformed header and an old timestamp are refused before the body is read, and a body that is too large is not read further. To learn why a delivery is refused, read the body yourself and call <c>TryVerifyAndRead</c>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="body"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="secret"/> is null, empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxBodyBytes"/> is zero, negative or larger than <see cref="Array.MaxLength"/> minus one.</exception>
    public static Task<HotkeyEvent?> VerifyAndReadAsync(Stream body, string? signature, string secret, DateTimeOffset? now = null, int maxBodyBytes = 1024 * 1024, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBodyBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxBodyBytes, Array.MaxLength - 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        return VerifyStreamAsync(body, signature, [secret], now ?? DateTimeOffset.UtcNow, maxBodyBytes, cancellationToken);
    }

    /// <summary>Reads a request body to its end, then authenticates it with any of several secrets before parsing.</summary>
    /// <param name="body">The request body, not read yet. It is not closed.</param>
    /// <param name="signature">The value of the <c>Hotkey-Signature</c> header: <c>t=&lt;unix seconds&gt;</c> followed by one to eight <c>,v1=&lt;64 hex characters&gt;</c> entries.</param>
    /// <param name="secrets">The signing secrets to accept. Each one is tried against every <c>v1</c> entry.</param>
    /// <param name="now">The current time, to check the timestamp against. When null, <see cref="DateTimeOffset.UtcNow"/> at the start of the call is used.</param>
    /// <param name="maxBodyBytes">The largest body to accept, in bytes. The default is 1 MiB.</param>
    /// <param name="cancellationToken">Cancels the reading of the body.</param>
    /// <returns>The event, or null if the body is larger than <paramref name="maxBodyBytes"/> or for the same reasons as the overload that takes a span.</returns>
    /// <remarks>A missing or malformed header and an old timestamp are refused before the body is read, and a body that is too large is not read further. To learn why a delivery is refused, read the body yourself and call <c>TryVerifyAndRead</c>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="body"/> is null.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="secrets"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="secrets"/> is empty, or one of its secrets is null, empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxBodyBytes"/> is zero, negative or larger than <see cref="Array.MaxLength"/> minus one.</exception>
    public static Task<HotkeyEvent?> VerifyAndReadAsync(Stream body, string? signature, IReadOnlyList<string> secrets, DateTimeOffset? now = null, int maxBodyBytes = 1024 * 1024, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBodyBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxBodyBytes, Array.MaxLength - 1);
        var copy = CheckSecrets(secrets);
        return VerifyStreamAsync(body, signature, copy, now ?? DateTimeOffset.UtcNow, maxBodyBytes, cancellationToken);
    }

    /// <summary>Authenticates the raw body before parsing, and says why it is refused.</summary>
    /// <param name="rawBody">The exact bytes of the request body, before any JSON parsing.</param>
    /// <param name="signature">The value of the <c>Hotkey-Signature</c> header: <c>t=&lt;unix seconds&gt;</c> followed by one to eight <c>,v1=&lt;64 hex characters&gt;</c> entries.</param>
    /// <param name="secret">The signing secret of the webhook endpoint (not the API key).</param>
    /// <param name="delivery">The event, or null when the result is false.</param>
    /// <param name="failure">The first check that failed, or <see cref="HotkeyWebhookFailure.None"/>. Log it, but do not send it to the caller.</param>
    /// <param name="now">The current time, to check the timestamp against. When null, <see cref="DateTimeOffset.UtcNow"/> is used.</param>
    /// <returns>True if the delivery is authentic and <paramref name="delivery"/> is set.</returns>
    /// <remarks>The checks are those of <c>VerifyAndRead</c>. A delivery can be sent more than once: deduplicate on <see cref="HotkeyEvent.Id"/>.</remarks>
    /// <exception cref="ArgumentException"><paramref name="secret"/> is null, empty or white space.</exception>
    public static bool TryVerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, string secret, [NotNullWhen(true)] out HotkeyEvent? delivery, out HotkeyWebhookFailure failure, DateTimeOffset? now = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        failure = Verify(rawBody, default, signature, new ReadOnlySpan<string>(in secret), now ?? DateTimeOffset.UtcNow, out delivery);
        return delivery is not null;
    }

    /// <summary>Authenticates the raw body with any of several secrets before parsing, and says why it is refused.</summary>
    /// <param name="rawBody">The exact bytes of the request body, before any JSON parsing.</param>
    /// <param name="signature">The value of the <c>Hotkey-Signature</c> header: <c>t=&lt;unix seconds&gt;</c> followed by one to eight <c>,v1=&lt;64 hex characters&gt;</c> entries.</param>
    /// <param name="secrets">The signing secrets to accept. Each one is tried against every <c>v1</c> entry.</param>
    /// <param name="delivery">The event, or null when the result is false.</param>
    /// <param name="failure">The first check that failed, or <see cref="HotkeyWebhookFailure.None"/>. Log it, but do not send it to the caller.</param>
    /// <param name="now">The current time, to check the timestamp against. When null, <see cref="DateTimeOffset.UtcNow"/> is used.</param>
    /// <returns>True if the delivery is authentic and <paramref name="delivery"/> is set.</returns>
    /// <remarks>The checks are those of <c>VerifyAndRead</c>. A delivery can be sent more than once: deduplicate on <see cref="HotkeyEvent.Id"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="secrets"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="secrets"/> is empty, or one of its secrets is null, empty or white space.</exception>
    public static bool TryVerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, IReadOnlyList<string> secrets, [NotNullWhen(true)] out HotkeyEvent? delivery, out HotkeyWebhookFailure failure, DateTimeOffset? now = null)
    {
        failure = Verify(rawBody, default, signature, CheckSecrets(secrets), now ?? DateTimeOffset.UtcNow, out delivery);
        return delivery is not null;
    }

    /// <summary>Authenticates the raw body before parsing, and says why it is refused.</summary>
    /// <param name="rawBody">The exact bytes of the request body, in one or more segments, such as the buffer of a <c>PipeReader</c>.</param>
    /// <param name="signature">The value of the <c>Hotkey-Signature</c> header: <c>t=&lt;unix seconds&gt;</c> followed by one to eight <c>,v1=&lt;64 hex characters&gt;</c> entries.</param>
    /// <param name="secret">The signing secret of the webhook endpoint (not the API key).</param>
    /// <param name="delivery">The event, or null when the result is false.</param>
    /// <param name="failure">The first check that failed, or <see cref="HotkeyWebhookFailure.None"/>. Log it, but do not send it to the caller.</param>
    /// <param name="now">The current time, to check the timestamp against. When null, <see cref="DateTimeOffset.UtcNow"/> is used.</param>
    /// <returns>True if the delivery is authentic and <paramref name="delivery"/> is set.</returns>
    /// <remarks>The checks are those of <c>VerifyAndRead</c>. A delivery can be sent more than once: deduplicate on <see cref="HotkeyEvent.Id"/>.</remarks>
    /// <exception cref="ArgumentException"><paramref name="secret"/> is null, empty or white space.</exception>
    public static bool TryVerifyAndRead(ReadOnlySequence<byte> rawBody, string? signature, string secret, [NotNullWhen(true)] out HotkeyEvent? delivery, out HotkeyWebhookFailure failure, DateTimeOffset? now = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        failure = Verify(default, rawBody, signature, new ReadOnlySpan<string>(in secret), now ?? DateTimeOffset.UtcNow, out delivery);
        return delivery is not null;
    }

    /// <summary>Authenticates the raw body with any of several secrets before parsing, and says why it is refused.</summary>
    /// <param name="rawBody">The exact bytes of the request body, in one or more segments, such as the buffer of a <c>PipeReader</c>.</param>
    /// <param name="signature">The value of the <c>Hotkey-Signature</c> header: <c>t=&lt;unix seconds&gt;</c> followed by one to eight <c>,v1=&lt;64 hex characters&gt;</c> entries.</param>
    /// <param name="secrets">The signing secrets to accept. Each one is tried against every <c>v1</c> entry.</param>
    /// <param name="delivery">The event, or null when the result is false.</param>
    /// <param name="failure">The first check that failed, or <see cref="HotkeyWebhookFailure.None"/>. Log it, but do not send it to the caller.</param>
    /// <param name="now">The current time, to check the timestamp against. When null, <see cref="DateTimeOffset.UtcNow"/> is used.</param>
    /// <returns>True if the delivery is authentic and <paramref name="delivery"/> is set.</returns>
    /// <remarks>The checks are those of <c>VerifyAndRead</c>. A delivery can be sent more than once: deduplicate on <see cref="HotkeyEvent.Id"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="secrets"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="secrets"/> is empty, or one of its secrets is null, empty or white space.</exception>
    public static bool TryVerifyAndRead(ReadOnlySequence<byte> rawBody, string? signature, IReadOnlyList<string> secrets, [NotNullWhen(true)] out HotkeyEvent? delivery, out HotkeyWebhookFailure failure, DateTimeOffset? now = null)
    {
        failure = Verify(default, rawBody, signature, CheckSecrets(secrets), now ?? DateTimeOffset.UtcNow, out delivery);
        return delivery is not null;
    }

    private static string[] CheckSecrets(IReadOnlyList<string> secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        if (secrets.Count == 0)
            throw new ArgumentException("Supply at least one webhook secret.", nameof(secrets));
        var copy = secrets as string[] ?? [.. secrets];
        foreach (var secret in copy)
            ArgumentException.ThrowIfNullOrWhiteSpace(secret, nameof(secrets));
        return copy;
    }

    private static async Task<HotkeyEvent?> VerifyStreamAsync(Stream body, string? signature, string[] secrets, DateTimeOffset now, int maxBodyBytes, CancellationToken cancellationToken)
    {
        // Do not spend memory on a body whose header is already wrong.
        if (CheckHeader(signature, now) != HotkeyWebhookFailure.None)
            return null;

        var buffer = ArrayPool<byte>.Shared.Rent(Math.Min(4096, maxBodyBytes + 1));
        var length = 0;
        try
        {
            while (true)
            {
                var read = await body.ReadAsync(buffer.AsMemory(length), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                    break;
                length += read;
                if (length > maxBodyBytes)
                    return null;
                if (length == buffer.Length)
                {
                    var larger = ArrayPool<byte>.Shared.Rent((int)Math.Min(2L * length, maxBodyBytes + 1L));
                    buffer.AsSpan(0, length).CopyTo(larger);
                    ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
                    buffer = larger;
                }
            }
            Verify(buffer.AsSpan(0, length), default, signature, secrets, now, out var delivery);
            return delivery;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static HotkeyWebhookFailure CheckHeader(string? signature, DateTimeOffset now) =>
        ReadHeader(signature, now, stackalloc byte[MaxSignatures * 32], out _, out _);

    // Reads "t=<unix seconds>" and the one to eight ",v1=<64 hex>" entries that follow into the expected digests.
    private static HotkeyWebhookFailure ReadHeader(string? signature, DateTimeOffset now, Span<byte> expected, out int count, out ReadOnlySpan<char> timestampText)
    {
        count = 0;
        timestampText = default;
        if (string.IsNullOrWhiteSpace(signature))
            return HotkeyWebhookFailure.MissingSignature;
        if (!signature.StartsWith("t=", StringComparison.Ordinal))
            return HotkeyWebhookFailure.MalformedSignature;

        var separator = signature.IndexOf(",v1=", StringComparison.Ordinal);
        if (separator < 3 || separator > 22)
            return HotkeyWebhookFailure.MalformedSignature;
        var entries = signature.AsSpan(separator);
        count = entries.Length / SignatureEntryLength;
        if (count is 0 or > MaxSignatures || entries.Length % SignatureEntryLength != 0)
            return HotkeyWebhookFailure.MalformedSignature;
        timestampText = signature.AsSpan(2, separator - 2);
        if (!long.TryParse(timestampText, NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp))
            return HotkeyWebhookFailure.MalformedSignature;

        for (var i = 0; i < count; i++)
        {
            var entry = entries.Slice(i * SignatureEntryLength, SignatureEntryLength);
            if (!entry.StartsWith(",v1=", StringComparison.Ordinal)
                || Convert.FromHexString(entry[4..], expected.Slice(i * 32, 32), out _, out var written) != OperationStatus.Done
                || written != 32)
                return HotkeyWebhookFailure.MalformedSignature;
        }

        var seconds = now.ToUnixTimeSeconds();
        return timestamp < seconds - 300 || timestamp > seconds + 300 ? HotkeyWebhookFailure.TimestampOutsideWindow : HotkeyWebhookFailure.None;
    }

    // The body is either in rawBody or in segments; the other one is empty.
    private static HotkeyWebhookFailure Verify(
        ReadOnlySpan<byte> rawBody, ReadOnlySequence<byte> segments, string? signature, ReadOnlySpan<string> secrets, DateTimeOffset now, out HotkeyEvent? delivery)
    {
        delivery = null;
        Span<byte> expected = stackalloc byte[MaxSignatures * 32];
        var failure = ReadHeader(signature, now, expected, out var count, out var timestampText);
        if (failure != HotkeyWebhookFailure.None)
            return failure;

        // Avoid heap allocations for the timestamp prefix and standard-length secrets.
        Span<byte> prefix = stackalloc byte[timestampText.Length + 1];
        for (var i = 0; i < timestampText.Length; i++)
            prefix[i] = (byte)timestampText[i];
        prefix[timestampText.Length] = (byte)'.';

        Span<byte> stackSecret = stackalloc byte[256];
        Span<byte> actual = stackalloc byte[32];
        var matched = false;
        foreach (var secret in secrets)
        {
            var secretByteCount = Encoding.UTF8.GetByteCount(secret);
            Span<byte> secretBytes = secretByteCount <= stackSecret.Length
                ? stackSecret[..secretByteCount]
                : new byte[secretByteCount];
            Encoding.UTF8.GetBytes(secret, secretBytes);
            try
            {
                using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, secretBytes);
                hmac.AppendData(prefix);
                hmac.AppendData(rawBody);
                foreach (var segment in segments)
                    hmac.AppendData(segment.Span);
                hmac.GetHashAndReset(actual);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(secretBytes);
            }

            // Compare with every entry, without stopping at a match, so the time taken does not depend on which one matched.
            for (var i = 0; i < count; i++)
                matched |= CryptographicOperations.FixedTimeEquals(expected.Slice(i * 32, 32), actual);
        }

        if (!matched)
            return HotkeyWebhookFailure.SignatureMismatch;

        try
        {
            var result = segments.IsEmpty ? JsonSerializer.Deserialize(rawBody, HotkeyJsonContext.Default.HotkeyEvent) : Read(segments);
            if (string.IsNullOrWhiteSpace(result?.Id) || string.IsNullOrWhiteSpace(result.Type))
                return HotkeyWebhookFailure.InvalidEvent;
            delivery = result;
            return HotkeyWebhookFailure.None;
        }
        catch (JsonException)
        {
            return HotkeyWebhookFailure.InvalidEvent;
        }
    }

    private static HotkeyEvent? Read(ReadOnlySequence<byte> segments)
    {
        var reader = new Utf8JsonReader(segments);
        var result = JsonSerializer.Deserialize(ref reader, HotkeyJsonContext.Default.HotkeyEvent);
        // Like the overload for a span, refuse anything but white space after the event: this throws.
        reader.Read();
        return result;
    }
}
