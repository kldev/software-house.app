using JasperFx;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Database;
using SoftHouse.Hosting.Errors;
using SoftHouse.Hosting.Health;
using SoftHouse.Hosting.Messaging;
using SoftHouse.Hosting.OpenApi;
using SoftHouse.Observability;
using SoftHouse.Sales;
using SoftHouse.Sales.Api.Endpoints;
using SoftHouse.Sales.Api.Infrastructure;
using SoftHouse.Sales.Seed;
using SoftHouse.Seed;
using SoftHouse.Seed.Users;
using SoftHouse.SharedKernel.Time;

var builder = WebApplication.CreateBuilder(args);
var seedEnabled = builder.Configuration.IsSeedEnabled();
{
    builder.AddObservability(SalesMessaging.ServiceName);
    builder.Services.AddGlobalExceptionHandler();
    builder.Services.AddSingleton<IClock, SystemClock>();
    builder.Services.AddDataSource();
    builder.Services.SetupMartenForHost(
        builder.Configuration,
        builder.Environment,
        SalesStore.Configure
    );
    builder.Host.SetupWolverineForHost(
        builder.Configuration,
        builder.Environment,
        SalesMessaging.ServiceName,
        options => SalesMessaging.Configure(options, seedEnabled)
    );
    builder.Services.AddSalesModule();
    if (seedEnabled)
    {
        builder.Services.AddSalesSeed();
        builder.Services.AddUserCatalogue(builder.Configuration);
    }
    builder.Services.AddJwtAuthentication();
    builder.Services.AddAppOpenApi();
    builder.Services.AddApiHealthChecks(builder.Configuration);
}

var app = builder.Build();
{
    // `codegen write` (the image build) writes Wolverine's handler code and exits - before the database and the
    // broker, neither of which exists while an image is built.
    if (WolverineCodegen.IsCommand(args))
    {
        Environment.ExitCode = await app.RunJasperFxCommands(args);
        return;
    }

    // Locally the host brings its database up to date; elsewhere it refuses to start on a database the DbMigrator
    // has not brought to this version yet.
    await app.Services.PrepareDatabaseAsync();

    app.UseCorrelationId();
    app.UseRequestLogging();
    // Before the rest, so a failure anywhere after it - authentication included - is ProblemDetails with a trace id.
    app.UseExceptionHandler();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapApiDocs();
    app.MapHealthEndpoints();
    app.MapSalesEndpoints(seedEnabled);

    app.Logger.LogInformation(
        "Sales API starting in {Environment}",
        app.Environment.EnvironmentName
    );

    await app.RunAsync();
}

/// <summary>The entry point type for tests (<c>WebApplicationFactory&lt;SalesApiEntryPoint&gt;</c>).</summary>
// ReSharper disable once ClassNeverInstantiated.Global - only names the assembly
public sealed class SalesApiEntryPoint;
