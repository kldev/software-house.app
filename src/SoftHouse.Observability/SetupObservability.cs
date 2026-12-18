using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace SoftHouse.Observability;

public static class SetupObservability
{
    /// <summary>The standard OpenTelemetry variable. Aspire sets it; a bare <c>dotnet run</c> and the tests do not.</summary>
    public const string OtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary><c>text</c> (default, for a terminal) or <c>json</c> (one event per line, for a log collector).</summary>
    public const string ConsoleFormatKey = "Observability:ConsoleFormat";

    private const string TextTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} <{SourceContext}>{NewLine}{Exception}";

    /// <summary>Probes and API documentation: no span, and no log line unless they fail.</summary>
    private static readonly string[] QuietPaths =
    [
        "/health",
        "/openapi",
        "/scalar",
        "/favicon.ico",
    ];

    /// <summary>
    /// Serilog decides what is logged (levels in the <c>Serilog</c> section - <c>Logging:LogLevel</c> has no effect)
    /// and writes the console; OpenTelemetry is the way out for logs, traces and metrics alike. Nothing leaves the
    /// process unless <see cref="OtlpEndpointKey"/> is set, but activities exist either way, so every ProblemDetails
    /// has its trace id.
    /// </summary>
    public static void AddObservability(this WebApplicationBuilder builder, string serviceName)
    {
        var exports = !string.IsNullOrWhiteSpace(builder.Configuration[OtlpEndpointKey]);

        builder.AddLogs(serviceName, exports);
        builder.AddTracesAndMetrics(serviceName, exports);
    }

    /// <summary>
    /// One line per request, with the route next to the path. Before everything that can answer or fail, so it times
    /// the whole request and sees the final status.
    /// </summary>
    public static void UseRequestLogging(this WebApplication app) =>
        app.UseSerilogRequestLogging(options =>
        {
            // This process's logger: the static Log.Logger is left alone (two hosts in one test process).
            options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
            options.MessageTemplate =
                "HTTP {RequestMethod:l} {RequestPath:l} responded {StatusCode} in {Elapsed:0.0} ms";
            options.GetLevel = (context, _, exception) =>
                exception is not null || context.Response.StatusCode >= 500 ? LogEventLevel.Error
                : IsQuiet(context.Request.Path) ? LogEventLevel.Verbose
                : LogEventLevel.Information;
            options.EnrichDiagnosticContext = (diagnostics, context) =>
            {
                if (context.GetEndpoint() is RouteEndpoint endpoint)
                    diagnostics.Set("Route", endpoint.RoutePattern.RawText);
            };
        });

    private static void AddLogs(
        this WebApplicationBuilder builder,
        string serviceName,
        bool exports
    )
    {
        var json = IsJson(builder.Configuration[ConsoleFormatKey]);

        // The default providers would write every event a second time.
        builder.Logging.ClearProviders();
        if (exports)
            builder.Logging.AddOpenTelemetry(options =>
            {
                options.IncludeFormattedMessage = true;
                options.IncludeScopes = true;
            });

        builder.Services.AddSerilog(
            (services, logger) =>
            {
                logger
                    .ReadFrom.Configuration(builder.Configuration)
                    .ReadFrom.Services(services)
                    .Enrich.FromLogContext()
                    .Enrich.WithProperty("ServiceName", serviceName);

                if (json)
                    logger.WriteTo.Console(new RenderedCompactJsonFormatter());
                else
                    logger.WriteTo.Console(outputTemplate: TextTemplate);
            },
            preserveStaticLogger: true,
            writeToProviders: true
        );
    }

    private static void AddTracesAndMetrics(
        this WebApplicationBuilder builder,
        string serviceName,
        bool exports
    )
    {
        var version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString();

        var telemetry = builder
            .Services.AddOpenTelemetry()
            .ConfigureResource(resource =>
                resource
                    .AddService(
                        serviceName,
                        serviceVersion: version,
                        serviceInstanceId: Environment.MachineName
                    )
                    .AddAttributes([
                        new("deployment.environment.name", builder.Environment.EnvironmentName),
                    ])
                    // Last, so OTEL_SERVICE_NAME and OTEL_RESOURCE_ATTRIBUTES win: Aspire names its resources there.
                    .AddEnvironmentVariableDetector()
            )
            .WithTracing(tracing =>
                tracing
                    // Asked only about a span without a parent; the others follow their parent.
                    .SetSampler(new ParentBasedSampler(new BackgroundPollingSampler()))
                    .AddSource(
                        TelemetryNames.Wolverine,
                        TelemetryNames.Marten,
                        TelemetryNames.Npgsql,
                        TelemetryNames.Yarp
                    )
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        options.Filter = context => !IsQuiet(context.Request.Path);
                        options.RecordException = true;
                    })
                    .AddHttpClientInstrumentation(options =>
                        options.FilterHttpRequestMessage = request =>
                            request.RequestUri is not { IsAbsoluteUri: true } uri
                            || !IsQuiet(uri.AbsolutePath)
                    )
            )
            .WithMetrics(metrics =>
                metrics
                    .AddMeter(
                        TelemetryNames.WolverineMeters,
                        TelemetryNames.Marten,
                        TelemetryNames.Npgsql,
                        TelemetryNames.Runtime
                    )
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    // A point on a latency chart leads to the trace of that request.
                    .SetExemplarFilter(ExemplarFilterType.TraceBased)
            );

        // The exporter reads the other OTEL_EXPORTER_OTLP_* variables (protocol, headers) itself.
        if (exports)
            telemetry.UseOtlpExporter();
    }

    private static bool IsJson(string? format) =>
        format?.ToLowerInvariant() switch
        {
            null or "" or "text" => false,
            "json" => true,
            _ => throw new InvalidOperationException(
                $"{ConsoleFormatKey} must be text or json, got '{format}'."
            ),
        };

    private static bool IsQuiet(PathString path) =>
        QuietPaths.Any(quiet => path.StartsWithSegments(quiet));
}
