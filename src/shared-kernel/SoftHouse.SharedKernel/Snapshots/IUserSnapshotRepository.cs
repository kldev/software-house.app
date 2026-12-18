using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.SharedKernel.Snapshots;

/// <summary>People as the modules see them. Owned by the host's user catalogue.</summary>
public interface IUserSnapshotRepository
{
    /// <summary>Whether the person exists at all. It says nothing about whose they are.</summary>
    Task<UserSnapshot?> GetUserAsync(Guid userId, CancellationToken ct);

    /// <summary>The person, or null when they are not in this organization - "not there", never "forbidden".</summary>
    Task<UserSnapshot?> GetUserAsync(
        Guid userId,
        OrganizationId organizationId,
        CancellationToken ct
    );

    /// <summary>Everybody in this organization, by name.</summary>
    Task<IReadOnlyList<UserSnapshot>> ListUsersAsync(
        OrganizationId organizationId,
        CancellationToken ct
    );
}

/// <param name="Roles">Names from <see cref="Security.Roles"/>.</param>
public sealed record UserSnapshot(
    Guid Id,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles
)
{
    public UserRef ToRef() => new(Id, DisplayName);
}
