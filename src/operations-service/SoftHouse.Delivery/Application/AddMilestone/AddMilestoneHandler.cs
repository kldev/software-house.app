using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Domain.ValueObjects;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.AddMilestone;

public static class AddMilestoneHandler
{
    public const string DueRequiredMessage = "The day it is due is required.";

    /// <summary>Also before the project starts, and with a day in the past: a plan is sometimes written down late.</summary>
    [AggregateHandler]
    public static (MilestoneAdded, Wolverine.Marten.Events) Handle(
        AddMilestone command,
        Project? project,
        IClock clock
    )
    {
        var found = DeliveryAccess.ProjectOfManager(
            project,
            command.ProjectId,
            command.OrganizationId,
            command.AddedBy
        );
        var dueOn = command.DueOn.GetValueOrDefault();
        var errors = new Errors();
        var name = errors.Take(MilestoneName.TryCreate(command.Name), nameof(command.Name));
        errors.Require(command.DueOn is not null, DueRequiredMessage, nameof(command.DueOn));
        errors.ThrowIfAny();

        var @event = new MilestoneAdded(
            found.Id,
            command.OrganizationId,
            Guid.CreateVersion7(),
            name.Value,
            dueOn,
            command.AddedBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
