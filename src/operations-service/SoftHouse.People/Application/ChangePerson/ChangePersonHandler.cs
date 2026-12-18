using Marten;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;
using Wolverine;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.People.Application.ChangePerson;

public static class ChangePersonHandler
{
    /// <summary>So an organization is never left without anybody who can add people.</summary>
    public const string OwnRoleMessage =
        "You cannot take the administrator's role from yourself. Ask another administrator.";

    public static void Configure(HandlerChain chain) => PeopleAccess.RunAgainWhenTaken(chain);

    public static async Task<OutgoingMessages> HandleAsync(
        ChangePerson command,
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
        var values = PersonValues.Create(
            person.Id,
            command.DisplayName,
            command.Email,
            command.Roles
        );
        if (
            command.ChangedBy == person.Id
            && person.Roles.Contains(Roles.OrganizationAdmin)
            && !values.Roles.Contains(Roles.OrganizationAdmin)
        )
            throw new BusinessRuleException(OwnRoleMessage);
        await PeopleAccess.EmailIsFreeAsync(session, values, ct);

        session.Update(
            person with
            {
                DisplayName = values.DisplayName,
                Email = values.Email,
                Roles = values.Roles,
                Account = accounts.AreManaged ? AccountState.Pending : person.Account,
            }
        );
        // Also when nothing is different: this is how a refused account is tried again.
        return accounts.AreManaged ? [new SynchronizeAccount.SynchronizeAccount(person.Id)] : [];
    }
}
