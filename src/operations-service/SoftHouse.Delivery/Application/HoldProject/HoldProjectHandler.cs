using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Domain.ValueObjects;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.HoldProject;

public static class HoldProjectHandler
{
    public const string NotActiveMessage = "Only an active project can be put on hold.";

    [AggregateHandler]
    public static (ProjectPutOnHold, Wolverine.Marten.Events) Handle(
        HoldProject command,
        Project? project,
        IClock clock
    )
    {
        var found = DeliveryAccess.ProjectOfManager(
            project,
            command.ProjectId,
            command.OrganizationId,
            command.PutOnHoldBy
        );
        if (found.Status != ProjectStatus.Active)
            throw new BusinessRuleException(NotActiveMessage);
        var errors = new Errors();
        var reason = errors.Take(StatusReason.TryCreate(command.Reason), nameof(command.Reason));
        errors.ThrowIfAny();

        var @event = new ProjectPutOnHold(
            found.Id,
            command.OrganizationId,
            reason.Value,
            command.PutOnHoldBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
