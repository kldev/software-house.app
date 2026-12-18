using Marten;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Tenant;
using Wolverine;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.People.Application.AddPerson;

public static class AddPersonHandler
{
    /// <summary>Says nothing about where: the person may be in another organization.</summary>
    public const string ExistsMessage = "This person cannot be added: the id is already in use.";

    public static void Configure(HandlerChain chain) => PeopleAccess.RunAgainWhenTaken(chain);

    public static async Task<OutgoingMessages> HandleAsync(
        AddPerson command,
        IDocumentSession session,
        IAccounts accounts,
        CancellationToken ct
    )
    {
        var organizationId = OrganizationId.From(command.OrganizationId);
        var values = PersonValues.Create(
            command.PersonId,
            command.DisplayName,
            command.Email,
            command.Roles
        );

        if (await session.LoadAsync<Organization>(organizationId.Value, ct) is null)
            throw new NotFoundException("Organization", organizationId.Value);
        if (await session.LoadAsync<Person>(values.Id, ct) is not null)
            throw new ConflictException(ExistsMessage);
        await PeopleAccess.EmailIsFreeAsync(session, values, ct);

        var opens = command.OpenAccount && accounts.AreManaged;
        session.Insert(
            new Person(
                values.Id,
                organizationId.Value,
                values.DisplayName,
                values.Email,
                values.Roles,
                opens ? AccountState.Pending : AccountState.External
            )
        );
        return opens ? [new SynchronizeAccount.SynchronizeAccount(values.Id)] : [];
    }
}
