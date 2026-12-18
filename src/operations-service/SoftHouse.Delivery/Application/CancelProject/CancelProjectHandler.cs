using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Domain.ValueObjects;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.CancelProject;

public static class CancelProjectHandler
{
    public const string NotPlannedMessage =
        "Only a planned project can be cancelled; close one that has started.";

    [AggregateHandler]
    public static (ProjectCancelled, Wolverine.Marten.Events) Handle(
        CancelProject command,
        Project? project,
        IClock clock
    )
    {
        var found = DeliveryAccess.ProjectOfManager(
            project,
            command.ProjectId,
            command.OrganizationId,
            command.CancelledBy
        );
        if (found.Status != ProjectStatus.Planned)
            throw new BusinessRuleException(NotPlannedMessage);
        var errors = new Errors();
        var reason = errors.Take(StatusReason.TryCreate(command.Reason), nameof(command.Reason));
        errors.ThrowIfAny();

        var @event = new ProjectCancelled(
            found.Id,
            command.OrganizationId,
            reason.Value,
            command.CancelledBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
