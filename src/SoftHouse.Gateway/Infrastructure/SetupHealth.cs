using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace SoftHouse.Gateway.Infrastructure;

public static class SetupHealth
{
    private const string ReadyTag = "ready";

    public static void AddGatewayHealthChecks(this IServiceCollection services)
    {
        services
            .AddHttpClient(DestinationsHealthCheck.ClientName)
            .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(3));
        services
            .AddHealthChecks()
            .AddCheck<DestinationsHealthCheck>("destinations", tags: [ReadyTag]);
    }

    /// <summary><c>/health/live</c>: the gateway answers. <c>/health/ready</c>: so does every host behind it.</summary>
    public static void MapHealthEndpoints(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks(
            "/health/ready",
            new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) }
        );
    }
}
