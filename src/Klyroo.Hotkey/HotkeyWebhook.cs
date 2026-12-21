using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Klyroo.Hotkey;

public static class HotkeyWebhook
{
    // ",v1=" followed by 64 hexadecimal characters.
    private const int SignatureEntryLength = 68;

    // A longer header is rejected before any hashing, so a hostile header cannot cost much.
    private const int MaxSignatures = 8;

    /// <summary>Authenticates the raw body before parsing. Use the verified event ID to deduplicate deliveries.</summary>
    public static HotkeyEvent? VerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, string secret, DateTimeOffset? now = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        return Verify(rawBody, signature, new ReadOnlySpan<string>(in secret), now);
    }

    public static HotkeyEvent? VerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, IReadOnlyList<string> secrets, DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        if (secrets.Count == 0)
            throw new ArgumentException("Supply at least one webhook secret.", nameof(secrets));
        var copy = secrets as string[] ?? [.. secrets];
        foreach (var secret in copy)
            ArgumentException.ThrowIfNullOrWhiteSpace(secret, nameof(secrets));
        return Verify(rawBody, signature, copy, now);
    }

    private static HotkeyEvent? Verify(ReadOnlySpan<byte> rawBody, string? signature, ReadOnlySpan<string> secrets, DateTimeOffset? now)
    {
        if (signature is null || !signature.StartsWith("t=", StringComparison.Ordinal))
            return null;

        // t=<unix seconds> followed by one to eight ",v1=<64 hex>" entries.
        var separator = signature.IndexOf(",v1=", StringComparison.Ordinal);
        if (separator < 3 || separator > 22)
            return null;
        var entries = signature.AsSpan(separator);
        var count = entries.Length / SignatureEntryLength;
        if (count is 0 or > MaxSignatures || entries.Length % SignatureEntryLength != 0)
            return null;
        var timestampText = signature.AsSpan(2, separator - 2);
        var seconds = (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        if (!long.TryParse(timestampText, NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp)
            || timestamp < seconds - 300 || timestamp > seconds + 300)
            return null;

        Span<byte> expected = stackalloc byte[MaxSignatures * 32];
        for (var i = 0; i < count; i++)
        {
            var entry = entries.Slice(i * SignatureEntryLength, SignatureEntryLength);
            if (!entry.StartsWith(",v1=", StringComparison.Ordinal)
                || Convert.FromHexString(entry[4..], expected.Slice(i * 32, 32), out _, out var written) != OperationStatus.Done
                || written != 32)
                return null;
        }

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
            return null;

        try
        {
            var result = JsonSerializer.Deserialize(rawBody, HotkeyJsonContext.Default.HotkeyEvent);
            return !string.IsNullOrWhiteSpace(result?.Id) && !string.IsNullOrWhiteSpace(result.Type) ? result : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
