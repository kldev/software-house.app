using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.RemoveMilestone;

public static class RemoveMilestoneHandler
{
    [AggregateHandler]
    public static (MilestoneRemoved, Wolverine.Marten.Events) Handle(
        RemoveMilestone command,
        Project? project,
        IClock clock
    )
    {
        var found = DeliveryAccess.ProjectOfManager(
            project,
            command.ProjectId,
            command.OrganizationId,
            command.RemovedBy
        );
        var milestone = DeliveryAccess.OpenMilestone(found, command.MilestoneId);

        var @event = new MilestoneRemoved(
            found.Id,
            command.OrganizationId,
            milestone.Id,
            command.RemovedBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
