using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.SharedKernel.Snapshots;

/// <summary>People as the modules see them. Owned by the People module.</summary>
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

    /// <summary>Everybody who can be chosen in this organization, by name: without those who are blocked.</summary>
    Task<IReadOnlyList<UserSnapshot>> ListUsersAsync(
        OrganizationId organizationId,
        CancellationToken ct
    );
}

/// <param name="Roles">Names from <see cref="Security.Roles"/>.</param>
/// <param name="IsBlocked">They can no longer sign in. What they did still names them.</param>
public sealed record UserSnapshot(
    Guid Id,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles,
    bool IsBlocked = false
)
{
    public UserRef ToRef() => new(Id, DisplayName);
}
