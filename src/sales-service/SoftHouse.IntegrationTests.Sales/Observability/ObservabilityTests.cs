using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog.Core;
using Serilog.Events;
using SoftHouse.Observability;

namespace SoftHouse.IntegrationTests.Sales.Observability;

/// <summary>The shared logging and telemetry setup on a TestServer. No database, no broker.</summary>
public sealed class ObservabilityTests
{
    /// <summary>Stands in for Npgsql: the same source name.</summary>
    private static readonly ActivitySource Database = new(TelemetryNames.Npgsql);

    [Fact]
    public async Task One_line_per_request_and_every_line_of_it_has_the_correlation_id()
    {
        var sink = new CollectingSink();
        await using var app = await StartAsync(sink);
        var request = new HttpRequestMessage(HttpMethod.Get, "/things/7");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "corr-42");

        var response = await app.GetTestClient().SendAsync(request);

        Assert.Equal(
            "corr-42",
            response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single()
        );
        var line = Assert.Single(sink.RequestLines);
        Assert.Equal(LogEventLevel.Information, line.Level);
        Assert.Equal("/things/{id}", Text(line, "Route"));
        var inside = Assert.Single(sink.Events, e => e.MessageTemplate.Text == "Reading {Thing}");
        Assert.All([line, inside], e =>
        {
            Assert.Equal("corr-42", Text(e, CorrelationIdMiddleware.PropertyName));
            Assert.Equal("test-api", Text(e, "ServiceName"));
            Assert.NotNull(e.TraceId);
        });
    }

    [Fact]
    public async Task Probes_are_quiet_until_they_fail_and_a_failed_request_is_an_error()
    {
        var sink = new CollectingSink();
        await using var app = await StartAsync(sink);

        await app.GetTestClient().GetAsync("/health/live");
        Assert.Empty(sink.RequestLines);

        await app.GetTestClient().GetAsync("/health/broken");
        Assert.Equal(LogEventLevel.Error, Assert.Single(sink.RequestLines).Level);
    }

    [Fact]
    public async Task Levels_come_from_the_serilog_section()
    {
        var sink = new CollectingSink();
        await using var app = await StartAsync(
            sink,
            new() { ["Serilog:MinimumLevel:Default"] = "Warning" }
        );

        await app.GetTestClient().GetAsync("/things/7");

        Assert.Empty(sink.Events);
    }

    [Fact]
    public async Task With_an_endpoint_logs_traces_and_metrics_are_exported()
    {
        await using var collector = await Collector.StartAsync();
        var app = await StartAsync(
            new CollectingSink(),
            new()
            {
                [SetupObservability.OtlpEndpointKey] = collector.Address,
                ["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf",
            }
        );

        await app.GetTestClient().GetAsync("/things/7");
        // Stopping flushes what the batches still hold.
        await app.StopAsync();
        await app.DisposeAsync();

        Assert.Equal(["/v1/logs", "/v1/metrics", "/v1/traces"], collector.Paths.Distinct().Order());
    }

    [Fact]
    public async Task Without_an_endpoint_nothing_is_registered_to_export()
    {
        await using var app = await StartAsync(new CollectingSink());

        Assert.Empty(app.Services.GetServices<ILoggerProvider>());
    }

    [Fact]
    public async Task Unknown_console_format_stops_the_start_naming_the_setting()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            StartAsync(
                new CollectingSink(),
                new() { [SetupObservability.ConsoleFormatKey] = "xml" }
            )
        );

        Assert.Contains("Observability:ConsoleFormat must be text or json", exception.Message);
    }

    [Fact]
    public async Task A_query_is_traced_inside_a_request_and_not_when_it_is_background_polling()
    {
        await using var app = await StartAsync(new CollectingSink());

        Activity.Current = null;
        using var polling = StartQuery();
        var insideRequest = await app.GetTestClient().GetStringAsync("/query");

        // A dropped root still exists, to carry a trace id; it is not recorded, so it is never exported.
        Assert.False(polling is { Recorded: true });
        Assert.Equal("recorded", insideRequest);
    }

    private static Activity? StartQuery() =>
        // ReSharper disable once ExplicitCallerInfoArgument - named as Npgsql names it, not after this method.
        Database.StartActivity("postgresql", ActivityKind.Client);

    private static string? Text(LogEvent e, string property) =>
        (e.Properties.GetValueOrDefault(property) as ScalarValue)?.Value as string;

    private static async Task<WebApplication> StartAsync(
        CollectingSink sink,
        Dictionary<string, string?>? settings = null
    )
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Testing" }
        );
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Serilog:MinimumLevel:Override:Microsoft"] = "Warning",
            }
        );
        builder.Configuration.AddInMemoryCollection(settings ?? []);
        builder.Services.AddSingleton<ILogEventSink>(sink);
        builder.AddObservability("test-api");

        var app = builder.Build();
        app.UseCorrelationId();
        app.UseRequestLogging();
        app.MapGet("/things/{id}", (int id, ILogger<ObservabilityTests> logger) =>
        {
            logger.LogInformation("Reading {Thing}", id);
            return "ok";
        });
        app.MapGet("/query", () =>
        {
            using var query = StartQuery();
            return query is { Recorded: true } ? "recorded" : "dropped";
        });
        app.MapGet("/health/live", () => "ok");
        app.MapGet("/health/broken", () => Results.StatusCode(503));
        await app.StartAsync();
        return app;
    }

    private sealed class CollectingSink : ILogEventSink
    {
        private readonly ConcurrentQueue<LogEvent> _events = new();

        public IEnumerable<LogEvent> Events => _events;

        public IEnumerable<LogEvent> RequestLines =>
            _events.Where(e => e.MessageTemplate.Text.StartsWith("HTTP {RequestMethod"));

        public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);
    }

    /// <summary>An OTLP collector that only remembers which signals arrived.</summary>
    private sealed class Collector(WebApplication app, ConcurrentQueue<string> paths)
        : IAsyncDisposable
    {
        public IEnumerable<string> Paths => paths;

        public string Address =>
            app
                .Services.GetRequiredService<IServer>()
                .Features.Get<IServerAddressesFeature>()!
                .Addresses.Single();

        public static async Task<Collector> StartAsync()
        {
            var paths = new ConcurrentQueue<string>();
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            var app = builder.Build();
            app.MapPost("/v1/{signal}", (string signal) =>
            {
                paths.Enqueue($"/v1/{signal}");
                return Results.Ok();
            });
            await app.StartAsync();
            return new Collector(app, paths);
        }

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }
}
