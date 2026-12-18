using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace SoftHouse.Web.Common;

public static class TrustedProxies
{
    /// <summary>
    /// Behind a proxy that ends HTTPS the web sees plain HTTP. Without the proxy's header the address to come back to
    /// after signing in would start with http.
    /// </summary>
    public static void AddTrustedProxies(this IServiceCollection services) =>
        services
            .AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<WebSettings>>(
                (forwarded, web) =>
                {
                    forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
                    foreach (var network in WebSettings.TrustedProxyNetworks(web.Value))
                        forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
                }
            );
}
