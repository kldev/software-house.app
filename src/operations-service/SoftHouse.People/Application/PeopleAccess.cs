using JasperFx;
using Marten;
using Marten.Exceptions;
using Npgsql;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Tenant;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.People.Application;

/// <summary>What the handlers of this module check in the same way.</summary>
public static class PeopleAccess
{
    /// <summary>Says nothing about where: the other person may be in another organization.</summary>
    public const string EmailTakenMessage = "This e-mail address cannot be used: it is taken.";

    /// <exception cref="NotFoundException">They do not exist or are in another organization.</exception>
    public static async Task<Person> PersonAsync(
        IDocumentSession session,
        Guid personId,
        Guid organizationId,
        CancellationToken ct
    ) =>
        await session.LoadAsync<Person>(personId, ct) is { } person
        && person.OrganizationId == OrganizationId.From(organizationId).Value
            ? person
            : throw new NotFoundException("Person", personId);

    /// <exception cref="ConflictException">Somebody else has this address, in any organization.</exception>
    public static async Task EmailIsFreeAsync(
        IDocumentSession session,
        PersonValues values,
        CancellationToken ct
    )
    {
        var address = values.Email.ToLowerInvariant();
        if (
            await session
                .Query<Person>()
                .AnyAsync(other => other.Email.ToLower() == address && other.Id != values.Id, ct)
        )
            throw new ConflictException(EmailTakenMessage);
    }

    /// <summary>Two at the same moment: run once more, the second one finds the first and is refused.</summary>
    public static void RunAgainWhenTaken(HandlerChain chain) =>
        chain
            .OnException<DocumentAlreadyExistsException>()
            .Or<MartenCommandException>(exception =>
                exception.InnerException
                    is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
            )
            .RetryOnce();
}
