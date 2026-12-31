namespace Klyroo.Hotkey;

/// <summary>The settings of a <see cref="HotkeyClient"/>: where it sends its requests, how it retries them and how much it reads.</summary>
/// <remarks>The client copies the values when it is created: a later change has no effect on it.</remarks>
public sealed class HotkeyClientOptions
{
    /// <summary>Gets or sets the address of the API. The default is <c>https://console.hotkey.so/v1/</c>.</summary>
    /// <value>An absolute HTTPS address without credentials, query or fragment. A missing final slash is added. HTTP is accepted for this machine only (<c>localhost</c>, <c>127.0.0.1</c>, <c>[::1]</c>), unless <see cref="AllowInsecureBaseAddress"/> is true.</value>
    /// <remarks>Every request carries the API key, so point it only at Hotkey, at a gateway you trust or at a local stand-in. It is checked when the client is created.</remarks>
    public Uri BaseAddress { get; set; } = HotkeyClient.DefaultBaseAddress;

    /// <summary>Gets or sets whether <see cref="BaseAddress"/> may be a plain HTTP address of another machine. The default is false.</summary>
    /// <remarks>With HTTP, anyone on the network path can read the API key, the handoff links and the content of the downloads. Set it only on a network where something else encrypts the traffic, such as a service mesh.</remarks>
    public bool AllowInsecureBaseAddress { get; set; }

    /// <summary>Gets or sets how many times a request is sent again after a passing fault. The default is 2, and 0 turns retries off.</summary>
    /// <value>From 0 to 10.</value>
    /// <remarks>Only requests that are safe to repeat are retried: reads, and writes that carry an <c>Idempotency-Key</c>. Deletes and <see cref="HotkeyClient.CreateEmbedAsync"/> are sent once whatever the value.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 0 to 10.</exception>
    public int MaxRetries
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 10);
            field = value;
        }
    } = 2;

    /// <summary>Gets or sets the longest delay the client waits before a retry. The default is 30 seconds.</summary>
    /// <value>From zero to one day.</value>
    /// <remarks>If Hotkey asks for a longer delay, the client throws <see cref="HotkeyException"/> at once with <see cref="HotkeyException.RetryAfter"/> set. The delays the client chooses itself never pass it.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or longer than one day.</exception>
    public TimeSpan MaxRetryDelay
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, TimeSpan.FromDays(1));
            field = value;
        }
    } = TimeSpan.FromSeconds(30);

    /// <summary>Gets or sets the largest successful JSON response body the client reads, in bytes. The default is 16 MiB. It is the first value of <see cref="HotkeyClient.MaxResponseBytes"/>.</summary>
    /// <value>A positive number of bytes, counted after decompression.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
    public long MaxResponseBytes
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 16 * 1024 * 1024;

    /// <summary>Gets or sets the clock of the retry delays. The default is <see cref="TimeProvider.System"/>. A test passes one it controls.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public TimeProvider TimeProvider
    {
        get;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = TimeProvider.System;
}
