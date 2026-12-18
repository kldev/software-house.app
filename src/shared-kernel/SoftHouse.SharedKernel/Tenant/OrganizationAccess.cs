using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.SharedKernel.Tenant;

/// <summary>
/// The wall between organizations, the same for every module. What belongs to another organization is "not found",
/// with the same words as what does not exist: a 403 would confirm that the id is somebody's.
/// </summary>
public static class OrganizationAccess
{
    public const string BlockedMessage = "This person is blocked and cannot be chosen.";

    /// <summary>
    /// The aggregate or document, when it exists and belongs to the caller's organization. The first line of a handler
    /// that changes something existing.
    /// </summary>
    /// <param name="found">What was loaded; null when there is nothing under this id.</param>
    /// <param name="organizationId">The caller's organization, from the token.</param>
    /// <param name="what">What the caller asked for, as the message names it: "Opportunity".</param>
    /// <param name="id">The id the caller asked for.</param>
    /// <exception cref="NotFoundException">It does not exist or is another organization's.</exception>
    public static T Found<T>(T? found, OrganizationId organizationId, string what, Guid id)
        where T : class, IOrganizationDomain =>
        found is not null && found.OrganizationId == organizationId
            ? found
            : throw new NotFoundException(what, id);

    /// <summary>
    /// A person named in a request - a new team member, another owner. Not for the caller, who comes from the token.
    /// </summary>
    /// <exception cref="NotFoundException">There is no such person in this organization.</exception>
    /// <exception cref="BusinessRuleException">They are blocked.</exception>
    public static async Task<UserSnapshot> UserAsync(
        IUserSnapshotRepository users,
        Guid userId,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var user = await users.GetUserAsync(userId, organizationId, ct)
            ?? throw new NotFoundException("User", userId);
        return user.IsBlocked ? throw new BusinessRuleException(BlockedMessage) : user;
    }
}
