using System.Net;
using Microsoft.Extensions.DependencyInjection;

namespace Klyroo.Hotkey;

/// <summary>Registers <see cref="HotkeyClient"/> in a dependency injection container.</summary>
public static class HotkeyServiceCollectionExtensions
{
    /// <summary>Registers the server-side Hotkey client alongside the services of a host application.</summary>
    /// <param name="services">The service collection to add the client to.</param>
    /// <param name="getApiKey">Returns the API key, for example from configuration. It is called each time a <see cref="HotkeyClient"/> is created.</param>
    /// <returns>The builder of the named <c>"Klyroo.Hotkey"</c> HTTP client, to add handlers or change its configuration.</returns>
    /// <remarks>
    /// The primary handler is a <see cref="System.Net.Http.SocketsHttpHandler"/> that does not follow redirects or store cookies, decompresses every
    /// supported encoding, recycles connections every 2 minutes, gives up connecting after 10 seconds and accepts response headers of up to 32 KiB.
    /// <see cref="HotkeyClient"/> is registered as a typed client, so each resolution creates a new instance.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="getApiKey"/> is null.</exception>
    public static IHttpClientBuilder AddKlyrooHotkey(this IServiceCollection services, Func<IServiceProvider, string> getApiKey)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(getApiKey);
        return services.AddHttpClient("Klyroo.Hotkey")
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectTimeout = TimeSpan.FromSeconds(10),
                MaxResponseHeadersLength = 32
            })
            .AddTypedClient((http, provider) => new HotkeyClient(http, getApiKey(provider)));
    }
}
