using JasperFx;
using Marten;
using SoftHouse.People.Documents;
using SoftHouse.People.Domain.ValueObjects;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Validation;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.People.Application.RegisterOrganization;

public static class RegisterOrganizationHandler
{
    public const string ExistsMessage = "An organization with this id already exists.";

    /// <summary>Two at the same moment: run once more, the second one finds the first and is refused.</summary>
    public static void Configure(HandlerChain chain) =>
        chain.OnException<DocumentAlreadyExistsException>().RetryOnce();

    public static async Task HandleAsync(
        RegisterOrganization command,
        IDocumentSession session,
        CancellationToken ct
    )
    {
        var id = OrganizationId.From(command.OrganizationId);
        var errors = new Errors();
        var name = errors.Take(OrganizationName.TryCreate(command.Name));
        errors.ThrowIfAny();

        if (await session.LoadAsync<Organization>(id.Value, ct) is not null)
            throw new ConflictException(ExistsMessage);
        session.Insert(new Organization(id.Value, name.Value));
    }
}
