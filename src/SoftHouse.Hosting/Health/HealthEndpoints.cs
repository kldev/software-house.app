using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace SoftHouse.Hosting.Health;

public static class HealthEndpoints
{
    /// <summary>Checks with this tag decide readiness; liveness runs none of them.</summary>
    public const string ReadyTag = "ready";

    internal static void AddSoftHouseHealthChecks(this IServiceCollection services) =>
        services
            .AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgres", tags: [ReadyTag])
            .AddCheck<RabbitMqHealthCheck>("rabbitmq", tags: [ReadyTag]);

    /// <summary>
    /// <c>/health/live</c>: the process answers. <c>/health/ready</c>: the database and the broker answer.
    /// Projections are not part of readiness - a lagging projection must not take the host out of the proxy.
    /// </summary>
    public static IEndpointRouteBuilder MapSoftHouseHealth(this IEndpointRouteBuilder endpoints)
    {
        // Probes (compose, the gateway) carry no token.
        endpoints
            .MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous();
        endpoints
            .MapHealthChecks(
                "/health/ready",
                new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) }
            )
            .AllowAnonymous();
        return endpoints;
    }
}
