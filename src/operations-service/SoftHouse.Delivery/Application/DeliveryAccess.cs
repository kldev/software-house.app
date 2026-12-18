using SoftHouse.Delivery.Domain;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Application;

/// <summary>What several handlers of Delivery ask before they change anything. It reads and refuses, never writes.</summary>
public static class DeliveryAccess
{
    public const string NotManagerMessage = "Only the manager of this project can change it.";

    public const string ClosedMessage =
        "The project is closed; nothing about it can change any more.";

    public const string CancelledMessage =
        "The project is cancelled; nothing about it can change any more.";

    public const string ReachedMessage =
        "This milestone is already reached; it cannot change any more.";

    /// <summary>The first line of a handler that changes a project: this organization's, and not ended.</summary>
    /// <exception cref="NotFoundException">It does not exist or is another organization's.</exception>
    /// <exception cref="BusinessRuleException">It is already closed or cancelled.</exception>
    public static Project ProjectToChange(Project? project, Guid projectId, Guid organizationId)
    {
        var found = OrganizationAccess.Found(
            project,
            OrganizationId.From(organizationId),
            "Project",
            projectId
        );
        return found.Status switch
        {
            ProjectStatus.Closed => throw new BusinessRuleException(ClosedMessage),
            ProjectStatus.Cancelled => throw new BusinessRuleException(CancelledMessage),
            _ => found,
        };
    }

    /// <summary>The same for what only the assigned manager may do.</summary>
    /// <exception cref="ForbiddenException">Somebody else runs it, or nobody yet.</exception>
    /// <inheritdoc cref="ProjectToChange"/>
    public static Project ProjectOfManager(
        Project? project,
        Guid projectId,
        Guid organizationId,
        UserRef caller
    )
    {
        var found = ProjectToChange(project, projectId, organizationId);
        return found.ManagerId == caller.Id
            ? found
            : throw new ForbiddenException(NotManagerMessage);
    }

    /// <exception cref="NotFoundException">The project has no such milestone.</exception>
    /// <exception cref="BusinessRuleException">It is already reached.</exception>
    public static Milestone OpenMilestone(Project project, Guid milestoneId)
    {
        var found = project.Milestones.FirstOrDefault(milestone => milestone.Id == milestoneId)
            ?? throw new NotFoundException("Milestone", milestoneId);
        return found.ReachedAt is null ? found : throw new BusinessRuleException(ReachedMessage);
    }
}
