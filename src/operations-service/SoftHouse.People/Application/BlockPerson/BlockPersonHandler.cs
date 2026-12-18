using Marten;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Exceptions;
using Wolverine;

namespace SoftHouse.People.Application.BlockPerson;

public static class BlockPersonHandler
{
    /// <summary>So an organization is never left without anybody who can add people.</summary>
    public const string SelfMessage = "You cannot block yourself. Ask another administrator.";

    public static async Task<OutgoingMessages> HandleAsync(
        BlockPerson command,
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
        if (command.BlockedBy == person.Id)
            throw new BusinessRuleException(SelfMessage);
        PeopleAccess.AccountsAreManaged(accounts);

        session.Update(person with { IsBlocked = true, Account = AccountState.Pending });
        return [new SynchronizeAccount.SynchronizeAccount(person.Id)];
    }
}
