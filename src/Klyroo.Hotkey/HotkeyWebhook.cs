using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Klyroo.Hotkey;

public static class HotkeyWebhook
{
    /// <summary>Authenticates the raw body before parsing. Use the verified event ID to deduplicate deliveries.</summary>
    public static HotkeyEvent? VerifyAndRead(ReadOnlySpan<byte> rawBody, string? signature, string secret, DateTimeOffset? now = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        if (signature is null || !signature.StartsWith("t=", StringComparison.Ordinal))
            return null;

        var separator = signature.IndexOf(",v1=", StringComparison.Ordinal);
        if (separator < 3 || signature.Length - separator != 68)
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

        using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret));
        hmac.AppendData(Encoding.ASCII.GetBytes(signature[2..separator] + "."));
        hmac.AppendData(rawBody);
        Span<byte> actual = stackalloc byte[32];
        hmac.GetHashAndReset(actual);
        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
            return null;

        try
        {
            var result = JsonSerializer.Deserialize<HotkeyEvent>(rawBody, HotkeyClient.Json);
            return !string.IsNullOrWhiteSpace(result?.Id) && !string.IsNullOrWhiteSpace(result.Type) ? result : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
