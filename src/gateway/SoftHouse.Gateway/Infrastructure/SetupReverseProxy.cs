namespace SoftHouse.Gateway.Infrastructure;

public static class SetupReverseProxy
{
    private const string SectionName = "ReverseProxy";

    /// <summary>
    /// Routes and clusters only from configuration: the gateway knows no domain, and each host checks the forwarded
    /// token itself.
    /// </summary>
    public static void AddGatewayReverseProxy(
        this IServiceCollection services,
        IConfiguration configuration
    ) => services.AddReverseProxy().LoadFromConfig(configuration.GetSection(SectionName));
}
