using JasperFx;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;
using SoftHouse.Hosting.Database;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.RabbitMQ;

namespace SoftHouse.Hosting.Messaging;

public static class SetupWolverine
{
    /// <summary>
    /// Wolverine on RabbitMQ with the durable outbox and inbox in the host's database. <paramref name="serviceName"/>
    /// names the host on the shared broker; <paramref name="configureMessaging"/> adds the host's modules (handler
    /// discovery, routes, listeners).
    /// </summary>
    public static void SetupWolverineForHost(
        this ConfigureHostBuilder host,
        IConfiguration configuration,
        IHostEnvironment environment,
        string serviceName,
        Action<WolverineOptions> configureMessaging
    )
    {
        var rabbitMq = RabbitMqSettings.FromConfiguration(configuration);

        host.UseWolverine(options =>
        {
            options.ServiceName = serviceName;
            // What cannot be handled goes to this host's own dead letter table (messages.wolverine_dead_letters), where it
            // can be read and replayed. By default it would go to one queue on the broker, shared by all hosts.
            options
                .UseRabbitMq(rabbitMq.ConnectionUri)
                .AutoProvision()
                .DisableDeadLetterQueueing();

            // The message is stored in the same transaction as the change that caused it, and sent after commit:
            // a broker outage delays a message, it never loses one.
            options.Policies.UseDurableOutboxOnAllSendingEndpoints();
            options.Policies.UseDurableInboxOnAllListeners();
            options.Policies.UseDurableLocalQueues();
            // A handler that touches Marten commits its session (and the outbox) without SaveChangesAsync.
            options.Policies.AutoApplyTransactions();

            // A brief database problem or a write race: try again a few times, then the dead letter table. Marten wraps
            // what fails while it saves in an exception of its own, so the cause inside counts too.
            options
                .OnException<NpgsqlException>()
                .OrInner<NpgsqlException>(exception => exception.IsTransient)
                .RetryWithCooldown(
                    TimeSpan.FromMilliseconds(100),
                    TimeSpan.FromMilliseconds(500),
                    TimeSpan.FromSeconds(2)
                );
            options
                .OnException<ConcurrencyException>()
                .RetryWithCooldown(TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(200));

            options.UseStaticCodeInImage();
            options.AutoBuildMessageStorageOnStartup = DatabaseStartup.SchemaCreation(
                configuration,
                environment
            );

            configureMessaging(options);
        });
    }
}
