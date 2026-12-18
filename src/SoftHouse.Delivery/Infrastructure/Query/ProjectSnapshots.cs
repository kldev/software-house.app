using Marten;
using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Projections;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Infrastructure.Query;

/// <summary>
/// From the project's stream, not the projection: somebody just put on a team can book hours at once. Public because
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

    private static ProjectSnapshotStatus StatusOf(ProjectStatus status) =>
        status switch
        {
            ProjectStatus.Planned => ProjectSnapshotStatus.Planned,
            ProjectStatus.Active => ProjectSnapshotStatus.Active,
            ProjectStatus.OnHold => ProjectSnapshotStatus.OnHold,
            ProjectStatus.Closed => ProjectSnapshotStatus.Closed,
            _ => ProjectSnapshotStatus.Unknown,
        };
}
