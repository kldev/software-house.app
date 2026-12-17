using Scalar.AspNetCore;

namespace SoftHouse.Gateway.Infrastructure;

public static class SetupApiDocs
{
    /// <summary>The gateway's own document: the demo token. The hosts' documents come through the proxy.</summary>
    public static void AddGatewayOpenApi(this IServiceCollection services) =>
        services.AddOpenApi("gateway");

    /// <summary>
    /// Scalar at <c>/scalar</c> with every document under the gateway's address: the hosts' through the proxy
    /// (routes sales-openapi and operations-openapi), so "Try it" goes through the gateway too.
    /// </summary>
    public static void MapApiDocs(this WebApplication app)
    {
        app.MapOpenApi();
        app.MapScalarApiReference(options =>
            options
                .WithTitle("SoftHouse API")
                .AddDocument("sales", "Sales API")
                .AddDocument("operations", "Operations API (Delivery, Timesheets)")
                .AddDocument("gateway", "Demo token")
        );
    }
}
