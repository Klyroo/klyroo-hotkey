using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Klyroo.Hotkey;

public static class HotkeyWebhook
{
    /// <summary>
    /// Verifies the webhook signature and reads the event if verification succeeds.
    /// Use the verified event ID to deduplicate deliveries.
    /// </summary>
    /// <param name="rawBody">The original bytes of the webhook request body.</param>
    /// <param name="signature">The value of the Hotkey-Signature request header.</param>
    /// <param name="secret">The secret key used to verify the webhook signature.</param>
    /// <param name="now">The time used to validate the signature timestamp. Defaults to the current UTC time if null.</param>
    /// <returns>The verified event, or null if verification or parsing fails.</returns>
    public static HotkeyEvent? VerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, string secret, DateTimeOffset? now = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        if (signature is null || !signature.StartsWith("t=", StringComparison.Ordinal))
            return null;

        var separator = signature.IndexOf(",v1=", StringComparison.Ordinal);
        if (separator < 3 || separator > 22 || signature.Length - separator != 68)
            return null;
        var timestampText = signature.AsSpan(2, separator - 2);
        var seconds = (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        if (!long.TryParse(timestampText, NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp)
            || timestamp < seconds - 300 || timestamp > seconds + 300)
            return null;

        Span<byte> expected = stackalloc byte[32];
        if (Convert.FromHexString(signature.AsSpan(separator + 4), expected, out _, out var written) != System.Buffers.OperationStatus.Done
            || written != expected.Length)
            return null;

        // Avoid heap allocations for the timestamp prefix and standard-length secrets.
        Span<byte> prefix = stackalloc byte[timestampText.Length + 1];
        for (var i = 0; i < timestampText.Length; i++)
            prefix[i] = (byte)timestampText[i];
        prefix[timestampText.Length] = (byte)'.';

        var secretByteCount = Encoding.UTF8.GetByteCount(secret);
        byte[]? rentedSecret = null;
        Span<byte> secretBytes = secretByteCount <= 256
            ? stackalloc byte[secretByteCount]
            : (rentedSecret = new byte[secretByteCount]);
        Encoding.UTF8.GetBytes(secret, secretBytes);

        Span<byte> actual = stackalloc byte[32];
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
            if (rentedSecret is not null)
                CryptographicOperations.ZeroMemory(rentedSecret);
        }

        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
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
