using Microsoft.Extensions.Diagnostics.HealthChecks;
using Yarp.ReverseProxy;

namespace SoftHouse.Gateway.Infrastructure;

/// <summary>
/// The gateway is ready when every host behind it is: <c>/health/ready</c> of each destination YARP knows, asked
/// at the address YARP itself would use.
/// </summary>
internal sealed class DestinationsHealthCheck(IProxyStateLookup proxy, IHttpClientFactory clients)
    : IHealthCheck
{
    public const string ClientName = "destination-health";

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        var client = clients.CreateClient(ClientName);
        var checks = proxy
            .GetClusters()
            .SelectMany(cluster =>
                cluster.Destinations.Select(destination =>
                    CheckAsync(
                        client,
                        cluster.ClusterId,
                        destination.Value.Model.Config.Address,
                        cancellationToken
                    )
                )
            );

        var results = await Task.WhenAll(checks);
        var down = results.Where(r => !r.Ready).Select(r => r.Cluster).Distinct().ToArray();
        var data = results.ToDictionary(
            r => r.Cluster,
            r => (object)(r.Ready ? "ready" : "not ready")
        );

        return down.Length == 0
            ? HealthCheckResult.Healthy(data: data)
            : HealthCheckResult.Unhealthy($"Not ready: {string.Join(", ", down)}.", data: data);
    }

    private static async Task<(string Cluster, bool Ready)> CheckAsync(
        HttpClient client,
        string cluster,
        string address,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var response = await client.GetAsync(
                new Uri(new Uri(address), "/health/ready"),
                cancellationToken
            );
            return (cluster, response.IsSuccessStatusCode);
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException)
        {
            return (cluster, false);
        }
    }
}
