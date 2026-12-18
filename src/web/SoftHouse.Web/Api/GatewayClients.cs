using Microsoft.Extensions.Options;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Bundle;
using SoftHouse.ApiClient.Gateway;
using SoftHouse.ApiClient.Operations;
using SoftHouse.ApiClient.Sales;
using SoftHouse.Web.Common;

namespace SoftHouse.Web.Api;

public static class GatewayClients
{
    /// <summary>The named HttpClient behind every generated client.</summary>
    private const string HttpClientName = "gateway";

    /// <summary>The generated clients, all at the gateway's address, with the token of the signed-in person.</summary>
    public static void AddGatewayClients(this IServiceCollection services)
    {
        services
            .AddHttpClient(HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30))
            // An open page keeps its client for hours; the connections are renewed under it.
            .UseSocketsHttpHandler(
                (handler, _) => handler.PooledConnectionLifetime = TimeSpan.FromMinutes(2)
            )
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan);

        services.AddScoped<SessionToken>();
        services.AddScoped(provider => new SalesClient(Adapter(provider, WithToken(provider))));
        services.AddScoped(provider => new OperationsClient(
            Adapter(provider, WithToken(provider))
        ));
        // Only for signing in, when there is no token yet.
        services.AddScoped(provider => new GatewayClient(
            Adapter(provider, new AnonymousAuthenticationProvider())
        ));
    }

    private static BaseBearerTokenAuthenticationProvider WithToken(IServiceProvider provider) =>
        new(provider.GetRequiredService<SessionToken>());

    private static IRequestAdapter Adapter(
        IServiceProvider provider,
        IAuthenticationProvider authentication
    ) =>
        new DefaultRequestAdapter(
            authentication,
            httpClient: provider
                .GetRequiredService<IHttpClientFactory>()
                .CreateClient(HttpClientName)
        )
        {
            BaseUrl = provider
                .GetRequiredService<IOptions<WebSettings>>()
                .Value.GatewayAddress.TrimEnd('/'),
        };
}
