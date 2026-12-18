using Marten;
using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Projections;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Infrastructure.Query;

/// <summary>
/// One project comes from its stream, not the projection: somebody just put on a team can book hours at once. Public because
/// Wolverine's generated code, in another assembly, creates it.
/// </summary>
public sealed class ProjectSnapshots(IDocumentSession session) : IProjectSnapshotRepository
{
    public async Task<ProjectSnapshot?> GetProjectAsync(
        Guid projectId,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var project = await session.Events.AggregateStreamAsync<ProjectDetails>(
            projectId,
            token: ct
        );
        if (project is null || project.OrganizationId != organizationId.Value)
            return null;

        return new ProjectSnapshot(
            project.Id,
            project.Name,
            project.Client.Name,
            project.PricingModel,
            StatusOf(project.Status)
        )
        {
            ManagerId = project.Manager?.Id,
            Members =
            [
                .. project.Team.Select(member => new ProjectMemberSnapshot(
                    member.Person.Id,
                    member.WorkTypes,
                    member.From,
                    member.To
                )),
            ],
        };
    }

    public async Task<IReadOnlyList<Guid>> GetManagedProjectIdsAsync(
        Guid managerId,
        OrganizationId organizationId,
        CancellationToken ct
    ) =>
        await session
            .Query<ProjectProjection>()
            .Where(p => p.OrganizationId == organizationId.Value && p.Manager!.Id == managerId)
            .Select(p => p.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ProjectSnapshot>> GetProjectsOfMemberAsync(
        Guid userId,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var ids = await session
            .Query<ProjectMembers>()
            .Where(p => p.OrganizationId == organizationId.Value && p.UserIds.Contains(userId))
            .Select(p => p.Id)
            .ToListAsync(ct);
        return await GetProjectsAsync(ids, organizationId, ct);
    }

    public async Task<IReadOnlyList<ProjectSnapshot>> GetProjectsInProgressAsync(
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var ids = await session
            .Query<ProjectProjection>()
            .Where(p =>
                p.OrganizationId == organizationId.Value
                && (p.Status == ProjectStatus.Active || p.Status == ProjectStatus.OnHold)
            )
            .Select(p => p.Id)
            .ToListAsync(ct);
        return await GetProjectsAsync(ids, organizationId, ct);
    }

    private async Task<IReadOnlyList<ProjectSnapshot>> GetProjectsAsync(
        IReadOnlyList<Guid> ids,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var projects = new List<ProjectSnapshot>();
        foreach (var id in ids)
            if (await GetProjectAsync(id, organizationId, ct) is { } project)
                projects.Add(project);
        return projects;
    }

    private static ProjectSnapshotStatus StatusOf(ProjectStatus status) =>
        status switch
        {
            ProjectStatus.Planned => ProjectSnapshotStatus.Planned,
            ProjectStatus.Active => ProjectSnapshotStatus.Active,
            ProjectStatus.OnHold => ProjectSnapshotStatus.OnHold,
            ProjectStatus.Closed => ProjectSnapshotStatus.Closed,
            ProjectStatus.Cancelled => ProjectSnapshotStatus.Cancelled,
            _ => ProjectSnapshotStatus.Unknown,
        };
}
