using Microsoft.Extensions.DependencyInjection;

namespace Klyroo.Hotkey;

public static class HotkeyServiceCollectionExtensions
{
    /// <summary>Registers the server-side Hotkey client alongside the services of a host application.</summary>
    public static IHttpClientBuilder AddKlyrooHotkey(this IServiceCollection services, Func<IServiceProvider, string> getApiKey)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(getApiKey);
        return services.AddHttpClient("Klyroo.Hotkey")
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false
            })
            .AddTypedClient((http, provider) => new HotkeyClient(http, getApiKey(provider)));
    }
}
