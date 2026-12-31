using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Klyroo.Hotkey;

/// <summary>Registers <see cref="HotkeyClient"/> and <see cref="IHotkeyClient"/> in a dependency injection container.</summary>
public static class HotkeyServiceCollectionExtensions
{
    /// <summary>Registers the server-side Hotkey client alongside the services of a host application, with the default settings.</summary>
    /// <param name="services">The service collection to add the client to.</param>
    /// <param name="getApiKey">Returns the API key, for example from configuration. It is called each time a <see cref="HotkeyClient"/> is created.</param>
    /// <returns>The builder of the named <c>"Klyroo.Hotkey"</c> HTTP client, to add handlers or change its configuration.</returns>
    /// <remarks>
    /// The primary handler is a <see cref="System.Net.Http.SocketsHttpHandler"/> that does not follow redirects or store cookies, decompresses every
    /// supported encoding, recycles connections every 2 minutes, gives up connecting after 10 seconds and accepts response headers of up to 32 KiB.
    /// <see cref="HotkeyClient"/> is registered as a typed client, so each resolution creates a new instance.
    /// <see cref="IHotkeyClient"/> resolves the same way, unless the collection already has a registration for it.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="getApiKey"/> is null.</exception>
    public static IHttpClientBuilder AddKlyrooHotkey(this IServiceCollection services, Func<IServiceProvider, string> getApiKey) =>
        AddKlyrooHotkey(services, getApiKey, static (_, _) => { });

    /// <summary>Registers the server-side Hotkey client alongside the services of a host application, with your settings.</summary>
    /// <param name="services">The service collection to add the client to.</param>
    /// <param name="getApiKey">Returns the API key, for example from configuration. It is called each time a <see cref="HotkeyClient"/> is created.</param>
    /// <param name="configure">Changes the settings. It is called each time a <see cref="HotkeyClient"/> is created, with new <see cref="HotkeyClientOptions"/>.</param>
    /// <returns>The builder of the named <c>"Klyroo.Hotkey"</c> HTTP client, to add handlers or change its configuration.</returns>
    /// <remarks>The HTTP client and the registrations are those of <see cref="AddKlyrooHotkey(IServiceCollection, Func{IServiceProvider, string})"/>. If you add a retry handler of your own, set <see cref="HotkeyClientOptions.MaxRetries"/> to 0, or both retry.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="services"/>, <paramref name="getApiKey"/> or <paramref name="configure"/> is null.</exception>
    public static IHttpClientBuilder AddKlyrooHotkey(this IServiceCollection services, Func<IServiceProvider, string> getApiKey, Action<IServiceProvider, HotkeyClientOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(getApiKey);
        ArgumentNullException.ThrowIfNull(configure);
        services.TryAddTransient<IHotkeyClient>(static provider => provider.GetRequiredService<HotkeyClient>());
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
            .AddTypedClient((http, provider) =>
            {
                var options = new HotkeyClientOptions();
                configure(provider, options);
                return new HotkeyClient(http, getApiKey(provider), options, provider.GetService<ILogger<HotkeyClient>>());
            });
    }
}
