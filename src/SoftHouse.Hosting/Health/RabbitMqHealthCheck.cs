using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using SoftHouse.Hosting.Messaging;

namespace SoftHouse.Hosting.Health;

/// <summary>
/// The broker accepts a connection on the host's vhost. A short-lived connection of its own: Wolverine's
/// connections are not exposed, and a probe every few seconds is cheap for RabbitMQ.
/// </summary>
internal sealed class RabbitMqHealthCheck(IConfiguration configuration) : IHealthCheck
{
    private readonly RabbitMqSettings _settings = RabbitMqSettings.FromConfiguration(configuration);

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        var factory = new ConnectionFactory
        {
            Uri = _settings.ConnectionUri,
            ClientProvidedName = "health-check",
            RequestedConnectionTimeout = TimeSpan.FromSeconds(3),
        };

        try
        {
            await using var connection = await factory.CreateConnectionAsync(cancellationToken);
            return connection.IsOpen
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy($"RabbitMQ connection to {_settings} is closed.");
        }
        catch (BrokerUnreachableException exception)
        {
            return HealthCheckResult.Unhealthy(
                $"RabbitMQ is not reachable at {_settings}.",
                exception
            );
        }
    }
}
