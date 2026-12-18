using Marten;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Exceptions;
using Wolverine;

namespace SoftHouse.People.Application.UnblockPerson;

public static class UnblockPersonHandler
{
    /// <summary>The last token of a blocked administrator still works for some minutes.</summary>
    public const string SelfMessage = "You cannot unblock yourself. Ask another administrator.";

    public static async Task<OutgoingMessages> HandleAsync(
        UnblockPerson command,
        IDocumentSession session,
        IAccounts accounts,
        CancellationToken ct
    )
    {
        var person = await PeopleAccess.PersonAsync(
            session,
            command.PersonId,
            command.OrganizationId,
            ct
        );
        if (command.UnblockedBy == person.Id)
            throw new BusinessRuleException(SelfMessage);
        PeopleAccess.AccountsAreManaged(accounts);

        session.Update(person with { IsBlocked = false, Account = AccountState.Pending });
        return [new SynchronizeAccount.SynchronizeAccount(person.Id)];
    }
}
