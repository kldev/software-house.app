using Marten.Events.Daemon;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SoftHouse.Hosting.Health;

public static class HealthEndpoints
{
    /// <summary>How long a projection may stand still with events waiting before it counts as stopped.</summary>
    public const string ProjectionStandstillKey = "Health:ProjectionStandstill";

    /// <summary>Checks with this tag decide readiness; liveness runs none of them.</summary>
    private const string ReadyTag = "ready";

    /// <summary>Marten's own tag of its check of the projections.</summary>
    private const string ProjectionsTag = "AsyncDaemon";

    /// <summary>A failed batch is tried again every few seconds; a projection that recovers is not reported.</summary>
    private static readonly TimeSpan DefaultProjectionStandstill = TimeSpan.FromSeconds(30);

    public static void AddApiHealthChecks(
        this IServiceCollection services,
        IConfiguration configuration
    ) =>
        services
            .AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgres", tags: [ReadyTag])
            .AddCheck<RabbitMqHealthCheck>("rabbitmq", tags: [ReadyTag])
            // One waiting event is enough: a projection can stop on the last one.
            .AddMartenAsyncDaemonHealthCheck(
                maxEventLag: 1,
                maxSameLagTime: configuration.GetValue(
                    ProjectionStandstillKey,
                    DefaultProjectionStandstill
                )
            );

    /// <summary>
    /// <c>/health/live</c>: the process answers. <c>/health/ready</c>: the database and the broker answer.
    /// <c>/health/projections</c>: no projection has stopped. It is not part of readiness - old data in one list or
    /// report must not take the host out of the proxy. The standstill is counted between calls, so something has to
    /// ask regularly: Aspire does, in a deployment the monitoring.
    /// </summary>
    public static void MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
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
        endpoints
            .MapHealthChecks(
                "/health/projections",
                new HealthCheckOptions
                {
                    Predicate = check => check.Tags.Contains(ProjectionsTag),
                    ResponseWriter = WriteReasonAsync,
                }
            )
            .AllowAnonymous();
    }

    /// <summary>The status and which projection it is about.</summary>
    private static Task WriteReasonAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "text/plain";
        var reasons = report
            .Entries.Values.Where(entry => entry.Status != HealthStatus.Healthy)
            .Select(entry => entry.Description)
            .OfType<string>();
        return context.Response.WriteAsync(
            string.Join('\n', reasons.Prepend(report.Status.ToString()))
        );
    }
}
