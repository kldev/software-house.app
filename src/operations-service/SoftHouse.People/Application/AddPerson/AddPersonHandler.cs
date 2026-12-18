using JasperFx;
using Marten;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Tenant;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.People.Application.AddPerson;

public static class AddPersonHandler
{
    /// <summary>Says nothing about where: the person may be in another organization.</summary>
    public const string ExistsMessage = "This person cannot be added: the id is already in use.";

    /// <summary>Two at the same moment: run once more, the second one finds the first and is refused.</summary>
    public static void Configure(HandlerChain chain) =>
        chain.OnException<DocumentAlreadyExistsException>().RetryOnce();

    public static async Task HandleAsync(
        AddPerson command,
        IDocumentSession session,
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

        session.Insert(
            new Person(
                values.Id,
                organizationId.Value,
                values.DisplayName,
                values.Email,
                values.Roles
            )
        );
    }
}
