using SoftHouse.Gateway.Auth;
using SoftHouse.Gateway.Infrastructure;
using SoftHouse.Observability;

var builder = WebApplication.CreateBuilder(args);
{
    builder.AddObservability("gateway");
    builder.Services.AddGatewayProblemDetails();
    builder.Services.AddGatewayReverseProxy(builder.Configuration);
    builder.Services.AddDemoTokens(builder.Configuration);
    builder.Services.AddGatewayCors(builder.Configuration);
    builder.Services.AddGatewayOpenApi();
    builder.Services.AddGatewayHealthChecks();
}

var app = builder.Build();
{
    // First: every response - errors and the gateway's own answers included - carries the correlation id, and every
    // log line of the request has it.
    app.UseCorrelationId();
    app.UseRequestLogging();
    app.UseGatewayErrors();
    app.UseGatewayCors();
    app.MapHealthEndpoints();
    app.MapApiDocs();
    app.MapDemoTokenEndpoints();
    app.MapReverseProxy();

    app.Logger.LogInformation("Gateway starting in {Environment}", app.Environment.EnvironmentName);

    await app.RunAsync();
}

/// <summary>The entry point type for tests (<c>WebApplicationFactory&lt;GatewayEntryPoint&gt;</c>).</summary>
// ReSharper disable once ClassNeverInstantiated.Global - only names the assembly
public sealed class GatewayEntryPoint;
