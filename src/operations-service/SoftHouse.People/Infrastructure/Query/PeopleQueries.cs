using Marten;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.People.Infrastructure.Query;

internal sealed class PeopleQueries(IQuerySession session) : IPeopleQueries
{
    public async Task<Person?> GetAsync(
        Guid personId,
        OrganizationId organizationId,
        CancellationToken ct
    ) =>
        await session.LoadAsync<Person>(personId, ct) is { } person
        && person.OrganizationId == organizationId.Value
            ? person
            : null;

    public async Task<IReadOnlyList<Person>> ListAsync(
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var people = await session
            .Query<Person>()
            .Where(person => person.OrganizationId == organizationId.Value)
            .ToListAsync(ct);
        // Here and not in the query: the order does not depend on the collation of the database.
        return [.. people.OrderBy(person => person.DisplayName, StringComparer.OrdinalIgnoreCase)];
    }
}
