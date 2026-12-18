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
}
