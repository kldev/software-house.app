using SoftHouse.Delivery.Events;

namespace SoftHouse.Delivery.Projections;

/// <summary>
/// Who has ever been on a project's team, kept by the async daemon: it finds the projects of a person. When they were
/// on it, and what they did, is in <see cref="ProjectDetails"/>.
/// </summary>
public sealed record ProjectMembers(Guid Id, Guid OrganizationId, IReadOnlyList<Guid> UserIds)
{
    public static ProjectMembers Create(ProjectPlanned @event) =>
        new(@event.ProjectId, @event.OrganizationId, []);

    /// <summary>Somebody who leaves stays here: hours of earlier days can still be booked.</summary>
    public ProjectMembers Apply(TeamMemberAdded @event) =>
        this with
        {
            UserIds = [.. UserIds.Union([@event.Person.Id])],
        };
}
