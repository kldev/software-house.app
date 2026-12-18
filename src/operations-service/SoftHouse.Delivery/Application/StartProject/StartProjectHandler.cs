using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.StartProject;

public static class StartProjectHandler
{
    public const string NotPlannedMessage = "Only a planned project can be started.";

    [AggregateHandler]
    public static (ProjectStarted, Wolverine.Marten.Events) Handle(
        StartProject command,
        Project? project,
        IClock clock
    )
    {
        var found = DeliveryAccess.ProjectOfManager(
            project,
            command.ProjectId,
            command.OrganizationId,
            command.StartedBy
        );
        if (found.Status != ProjectStatus.Planned)
            throw new BusinessRuleException(NotPlannedMessage);

        var @event = new ProjectStarted(
            found.Id,
            command.OrganizationId,
            command.StartedBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
