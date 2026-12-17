using JasperFx;
using JasperFx.Events.Daemon;
using Marten;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Database;
using SoftHouse.Hosting.Errors;
using SoftHouse.Hosting.Health;
using SoftHouse.Hosting.Messaging;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.RabbitMQ;

namespace SoftHouse.Hosting;

public static class SoftHouseHosting
{
    /// <summary>
    /// What both hosts share: one PostgreSQL pool, Marten (event store and documents) with the async daemon,
    /// Wolverine on RabbitMQ with a durable outbox and inbox in the same database, and health checks. The host adds
    /// only its modules through <paramref name="options"/>. Every exception becomes ProblemDetails
    /// (<see cref="GlobalExceptionHandler"/>).
    /// </summary>
    public static WebApplicationBuilder AddSoftHouseHosting(
        this WebApplicationBuilder builder,
        SoftHouseHostOptions options
    )
    {
        var configuration = builder.Configuration;
        var environment = builder.Environment;
        var rabbitMq = RabbitMqSettings.FromConfiguration(configuration);
        var schemaCreation = DatabaseStartup.SchemaCreation(configuration, environment);

        builder.Services.AddSingleton(rabbitMq);
        builder.Services.AddPostgresDataSource();

        builder
            .Services.AddMarten(store =>
            {
                HostStore.Configure(store);
                options.ConfigureMarten(store);
                // Locally the store patches itself as it goes; elsewhere it changes nothing and the DbMigrator has
                // applied the same configuration before this version started.
                store.AutoCreateSchemaObjects = schemaCreation;
            })
            .UseNpgsqlDataSource()
            // One node runs the async projections at a time; another takes over when it stops.
            .AddAsyncDaemon(DaemonMode.HotCold)
            .IntegrateWithWolverine(wolverine =>
                wolverine.MessageStorageSchemaName = HostStore.MessageStorageSchema
            );

        builder.Host.UseWolverine(wolverine =>
        {
            wolverine.ServiceName = options.ServiceName;

            wolverine.UseRabbitMq(rabbitMq.ConnectionUri).AutoProvision();

            // The message is stored in the same transaction as the change that caused it, and sent after commit:
            // a broker outage delays a message, it never loses one.
            wolverine.Policies.UseDurableOutboxOnAllSendingEndpoints();
            wolverine.Policies.UseDurableInboxOnAllListeners();
            wolverine.Policies.UseDurableLocalQueues();
            // A handler that touches Marten commits its session (and the outbox) without SaveChangesAsync.
            wolverine.Policies.AutoApplyTransactions();

            // A brief database problem or a write race: try again a few times, then the dead letter table.
            wolverine
                .OnException<NpgsqlException>()
                .RetryWithCooldown(
                    TimeSpan.FromMilliseconds(100),
                    TimeSpan.FromMilliseconds(500),
                    TimeSpan.FromSeconds(2)
                );
            wolverine
                .OnException<ConcurrencyException>()
                .RetryWithCooldown(TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(200));

            wolverine.UseStaticCodeInImage();
            wolverine.AutoBuildMessageStorageOnStartup = schemaCreation;

            options.ConfigureWolverine(wolverine);
        });

        builder.Services.AddSoftHouseProblemDetails();
        builder.Services.AddSoftHouseAuth();
        builder.Services.AddSoftHouseHealthChecks();
        return builder;
    }

    /// <summary>
    /// The shared part of the pipeline: exceptions to ProblemDetails first, so it covers everything after it; the
    /// token and the policies; then <c>/health/live</c> and <c>/health/ready</c>, open to anyone.
    /// </summary>
    public static WebApplication UseSoftHouseHosting(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapSoftHouseHealth();
        return app;
    }
}
