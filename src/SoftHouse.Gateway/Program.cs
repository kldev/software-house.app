using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using SoftHouse.Gateway.Auth;
using SoftHouse.Gateway.Infrastructure;
using Yarp.ReverseProxy.Forwarder;

var builder = WebApplication.CreateBuilder(args);

// The gateway knows no domain: routes and clusters come from configuration (ReverseProxy section), each host
// checks the forwarded token itself.
builder
    .Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder
    .Services.AddOptions<TokenSettings>()
    .BindConfiguration(TokenSettings.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<TokenSettings>, TokenSettingsValidation>();
builder.Services.AddOptions<DemoUsersSettings>().BindConfiguration(DemoUsersSettings.SectionName);
builder.Services.AddSingleton(TimeProvider.System);

var cors = builder.Configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>()
    ?? new CorsSettings();
builder.Services.AddCors(options =>
    options.AddPolicy(CorsSettings.PolicyName, policy =>
        policy
            .WithOrigins(cors.AllowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders(CorrelationIdMiddleware.HeaderName)
    )
);

builder.Services.AddProblemDetails(options =>
    // The bare W3C trace id, like the hosts': the value a trace viewer searches by.
    options.CustomizeProblemDetails = context =>
    {
        if (System.Diagnostics.Activity.Current is { } activity)
            context.ProblemDetails.Extensions["traceId"] = activity.TraceId.ToString();
    }
);
builder
    .Services.AddHttpClient(DestinationsHealthCheck.ClientName)
    .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(3));
builder
    .Services.AddHealthChecks()
    .AddCheck<DestinationsHealthCheck>("destinations", tags: ["ready"]);

// The gateway's own document (the demo token); the hosts' documents come through the proxy.
builder.Services.AddOpenApi("gateway");

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages(WriteGatewayProblemAsync);
app.UseCors(CorsSettings.PolicyName);

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }
);

app.MapOpenApi();
app.MapScalarApiReference(options =>
    options
        .WithTitle("SoftHouse API")
        .AddDocument("sales", "Sales API")
        .AddDocument("operations", "Operations API (Delivery, Timesheets)")
        .AddDocument("gateway", "Demo token")
);

app.MapDemoTokenEndpoints();
app.MapReverseProxy();

app.Run();

// A failure of the gateway itself (a host that does not answer: 502, 503, 504; a path no route knows: 404) is
// ProblemDetails like every other error. An answer a host gave - its own 401, 404 - passes through untouched.
static async Task WriteGatewayProblemAsync(StatusCodeContext context)
{
    var http = context.HttpContext;
    var proxied = http.Features.Get<Yarp.ReverseProxy.Model.IReverseProxyFeature>() is not null;
    var proxyError = http.Features.Get<IForwarderErrorFeature>();
    if (proxied && proxyError is null)
        return;

    var detail = proxyError is null
        ? "No service handles this path."
        : "The service behind this path did not answer. Try again in a moment.";

    await http
        .RequestServices.GetRequiredService<IProblemDetailsService>()
        .WriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = http,
                ProblemDetails = { Status = http.Response.StatusCode, Detail = detail },
            }
        );
}

/// <summary>The entry point type for tests (<c>WebApplicationFactory&lt;GatewayEntryPoint&gt;</c>).</summary>
public sealed class GatewayEntryPoint;
