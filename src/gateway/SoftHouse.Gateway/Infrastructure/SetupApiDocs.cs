using Scalar.AspNetCore;

namespace SoftHouse.Gateway.Infrastructure;

public static class SetupApiDocs
{
    /// <summary>
    /// Scalar at <c>/scalar</c> with every document under the gateway's address: the hosts' through the proxy
    /// (routes sales-openapi and operations-openapi), so "Try it" goes through the gateway too.
    /// </summary>
    public static void MapApiDocs(this WebApplication app) =>
        app.MapScalarApiReference(options =>
            options
                .WithTitle("SoftHouse API")
                .AddDocument("sales", "Sales API")
                .AddDocument("operations", "Operations API (Delivery, Timesheets)")
        );
}
