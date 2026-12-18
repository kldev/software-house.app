using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.ReachMilestone;

public static class ReachMilestoneHandler
{
    public const string NotStartedMessage =
        "A milestone can be reached only after the project has started.";

    [AggregateHandler]
    public static (MilestoneReached, Wolverine.Marten.Events) Handle(
        ReachMilestone command,
        Project? project,
        IClock clock
    )
    {
        var found = DeliveryAccess.ProjectOfManager(
            project,
            command.ProjectId,
            command.OrganizationId,
            command.ReachedBy
        );
        var milestone = DeliveryAccess.OpenMilestone(found, command.MilestoneId);
        if (found.Status == ProjectStatus.Planned)
            throw new BusinessRuleException(NotStartedMessage);

        var @event = new MilestoneReached(
            found.Id,
            command.OrganizationId,
            milestone.Id,
            command.ReachedBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
