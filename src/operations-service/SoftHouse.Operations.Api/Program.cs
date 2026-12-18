using JasperFx;
using SoftHouse.Delivery;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Database;
using SoftHouse.Hosting.Errors;
using SoftHouse.Hosting.Health;
using SoftHouse.Hosting.Messaging;
using SoftHouse.Hosting.OpenApi;
using SoftHouse.Observability;
using SoftHouse.Operations.Api.Endpoints;
using SoftHouse.Operations.Api.Infrastructure;
using SoftHouse.Operations.Seed;
using SoftHouse.People;
using SoftHouse.Seed;
using SoftHouse.SharedKernel.Time;
using SoftHouse.Timesheets;

var builder = WebApplication.CreateBuilder(args);
var seedEnabled = builder.Configuration.IsSeedEnabled();
{
    builder.AddObservability(OperationsMessaging.ServiceName);
    builder.Services.AddGlobalExceptionHandler();
    builder.Services.AddSingleton<IClock, SystemClock>();
    builder.Services.AddDataSource();
    builder.Services.SetupMartenForHost(
        builder.Configuration,
        builder.Environment,
        OperationsStore.Configure
    );
    builder.Host.SetupWolverineForHost(
        builder.Configuration,
        builder.Environment,
        OperationsMessaging.ServiceName,
        options => OperationsMessaging.Configure(options, seedEnabled)
    );
    builder.Services.AddPeopleModule();
    builder.Services.AddDeliveryModule();
    builder.Services.AddTimesheetsModule();
    if (seedEnabled)
    {
        builder.Services.AddSeedClock();
        builder.Services.AddDemoPeopleImport(builder.Configuration);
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
    app.MapOperationsEndpoints();

    app.Logger.LogInformation(
        "Operations API starting in {Environment}",
        app.Environment.EnvironmentName
    );

    await app.RunAsync();
}

/// <summary>The entry point type for tests (<c>WebApplicationFactory&lt;OperationsApiEntryPoint&gt;</c>).</summary>
// ReSharper disable once ClassNeverInstantiated.Global - only names the assembly
public sealed class OperationsApiEntryPoint;
