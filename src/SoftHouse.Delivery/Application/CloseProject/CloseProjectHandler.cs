using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.CloseProject;

public static class CloseProjectHandler
{
    public const string NotStartedMessage = "Only a started project can be closed.";

    /// <summary>Also from a hold: a client may end the project while the work is stopped.</summary>
    [AggregateHandler]
    public static (ProjectClosed, Wolverine.Marten.Events) Handle(
        CloseProject command,
        Project? project,
        IClock clock
    )
    {
        var found = DeliveryAccess.ProjectOfManager(
            project,
            command.ProjectId,
            command.OrganizationId,
            command.ClosedBy
        );
        if (found.Status == ProjectStatus.Planned)
            throw new BusinessRuleException(NotStartedMessage);

        var @event = new ProjectClosed(
            found.Id,
            command.OrganizationId,
            command.ClosedBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
