using JasperFx;
using Marten;
using Microsoft.Extensions.Logging;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Documents;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.People.Application.SynchronizeAccount;

public static class SynchronizeAccountHandler
{
    /// <summary>
    /// A provider that does not answer is asked until it does: the person is already in the database, and without an
    /// account they cannot sign in. HttpClient reports its own timeout as a cancelled task.
    /// </summary>
    public static void Configure(HandlerChain chain)
    {
        chain
            .OnException<HttpRequestException>()
            .Or<TaskCanceledException>()
            .ScheduleRetryIndefinitely(
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(10),
                TimeSpan.FromMinutes(1),
                TimeSpan.FromMinutes(10)
            );
        // The person was changed while the provider was being told: tell it again, with the new values.
        chain
            .OnException<ConcurrencyException>()
            .RetryWithCooldown(
                TimeSpan.FromMilliseconds(50),
                TimeSpan.FromMilliseconds(200),
                TimeSpan.FromSeconds(1)
            );
    }

    public static async Task HandleAsync(
        SynchronizeAccount message,
        IDocumentSession session,
        IAccounts accounts,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (
            !accounts.AreManaged
            || await session.LoadAsync<Person>(message.PersonId, ct) is not { } person
        )
            return;

        var state = AccountState.Ready;
        try
        {
            await accounts.SynchronizeAsync(person, ct);
        }
        catch (AccountRefusedException refused)
        {
            logger.LogWarning(refused, "The account of person {PersonId} was refused", person.Id);
            state = AccountState.Refused;
        }
        session.Update(person with { Account = state });
    }
}
