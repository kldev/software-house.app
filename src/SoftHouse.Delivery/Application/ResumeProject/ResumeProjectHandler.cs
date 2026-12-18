using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.ResumeProject;

public static class ResumeProjectHandler
{
    public const string NotOnHoldMessage = "Only a project on hold can be resumed.";

    [AggregateHandler]
    public static (ProjectResumed, Wolverine.Marten.Events) Handle(
        ResumeProject command,
        Project? project,
        IClock clock
    )
    {
        var found = DeliveryAccess.ProjectOfManager(
            project,
            command.ProjectId,
            command.OrganizationId,
            command.ResumedBy
        );
        if (found.Status != ProjectStatus.OnHold)
            throw new BusinessRuleException(NotOnHoldMessage);

        var @event = new ProjectResumed(
            found.Id,
            command.OrganizationId,
            command.ResumedBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
