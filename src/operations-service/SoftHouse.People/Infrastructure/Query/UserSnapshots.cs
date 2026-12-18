using Marten;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.People.Infrastructure.Query;

/// <summary>Public because Wolverine's generated code, in another assembly, creates it.</summary>
public sealed class UserSnapshots(IDocumentSession session) : IUserSnapshotRepository
{
    public async Task<UserSnapshot?> GetUserAsync(Guid userId, CancellationToken ct) =>
        await session.LoadAsync<Person>(userId, ct) is { } person ? ToSnapshot(person) : null;

    public async Task<UserSnapshot?> GetUserAsync(
        Guid userId,
        OrganizationId organizationId,
        CancellationToken ct
    ) =>
        await session.LoadAsync<Person>(userId, ct) is { } person
        && person.OrganizationId == organizationId.Value
            ? ToSnapshot(person)
            : null;

    public async Task<IReadOnlyList<UserSnapshot>> ListUsersAsync(
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var people = await session
            .Query<Person>()
            .Where(person => person.OrganizationId == organizationId.Value)
            .ToListAsync(ct);
        // Here and not in the query: the order does not depend on the collation of the database.
        return
        [
            .. people
                // In the query it would lose those saved before there was such a value.
                .Where(person => !person.IsBlocked)
                .OrderBy(person => person.DisplayName, StringComparer.OrdinalIgnoreCase)
                .Select(ToSnapshot),
        ];
    }

    private static UserSnapshot ToSnapshot(Person person) =>
        new(person.Id, person.DisplayName, person.Email, person.Roles, person.IsBlocked);
}
