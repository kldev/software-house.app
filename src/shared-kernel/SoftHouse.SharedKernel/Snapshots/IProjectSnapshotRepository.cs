using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.SharedKernel.Snapshots;

/// <summary>
/// Projects as Timesheets sees them when hours are booked. Delivery implements it, so it may be asked only in the host
/// that runs Delivery.
/// </summary>
public interface IProjectSnapshotRepository
{
    /// <summary>
    /// The project as of its last event, or null when it is not this organization's - "not there", never "forbidden".
    /// </summary>
    Task<ProjectSnapshot?> GetProjectAsync(
        Guid projectId,
        OrganizationId organizationId,
        CancellationToken ct
    );

    /// <summary>
    /// Every project this person runs now, also a closed one. For lists: a change made a moment ago may not be there
    /// yet, so a rule asks <see cref="GetProjectAsync"/>.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetManagedProjectIdsAsync(
        Guid managerId,
        OrganizationId organizationId,
        CancellationToken ct
    );

    /// <summary>
    /// Every project this person is or was on the team of, also a closed one, each as of its last event. Somebody who
    /// joined a moment ago may not find the project here yet.
    /// </summary>
    Task<IReadOnlyList<ProjectSnapshot>> GetProjectsOfMemberAsync(
        Guid userId,
        OrganizationId organizationId,
        CancellationToken ct
    );

    /// <summary>
    /// Every project hours can be booked on now: started and not closed, also on hold. Which ones they are may be a
    /// moment late; each is as of its last event.
    /// </summary>
    Task<IReadOnlyList<ProjectSnapshot>> GetProjectsInProgressAsync(
        OrganizationId organizationId,
        CancellationToken ct
    );
}

/// <summary>
/// What a rule about booking hours needs. <see cref="Status"/>, <see cref="ManagerId"/> and <see cref="Members"/> default to "we do not know",
/// on which a rule refuses.
/// </summary>
public sealed record ProjectSnapshot(
    Guid Id,
    string Name,
    string ClientName,
    PricingModel PricingModel,
    ProjectSnapshotStatus Status = ProjectSnapshotStatus.Unknown
)
{
    /// <summary>Who approves the hours; null when nobody runs the project yet.</summary>
    public Guid? ManagerId { get; init; }

    public IReadOnlyList<ProjectMemberSnapshot> Members { get; init; } = [];

    public ProjectRef ToRef() => new(Id, Name, ClientName);
}

public enum ProjectSnapshotStatus
{
    Unknown = 0,
    Planned = 1,
    Active = 2,
    OnHold = 3,
    Closed = 4,
    Cancelled = 5,
}

/// <param name="WorkTypes">What the person may book on this project.</param>
/// <param name="From">The first day of the membership.</param>
/// <param name="To">The last day, included; null while it is open.</param>
public sealed record ProjectMemberSnapshot(
    Guid UserId,
    IReadOnlyList<WorkType> WorkTypes,
    DateOnly From,
    DateOnly? To
)
{
    /// <summary>On the team on at least one of these days.</summary>
    public bool IsWithin(DateOnly firstDay, DateOnly lastDay) =>
        From <= lastDay && (To is null || firstDay <= To);
}
