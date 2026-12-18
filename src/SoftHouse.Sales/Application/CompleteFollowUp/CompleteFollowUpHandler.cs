using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Sales.Application.CompleteFollowUp;

public static class CompleteFollowUpHandler
{
    public const string AlreadyCompletedMessage = "This follow-up is already completed.";

    /// <summary>
    /// Also on a closed opportunity: one planned before the closing, or added by the system to a won one, still gets done.
    /// </summary>
    [AggregateHandler]
    public static (FollowUpCompleted, Wolverine.Marten.Events) Handle(
        CompleteFollowUp command,
        Opportunity? opportunity,
        IClock clock
    )
    {
        var found = SalesAccess.OpportunityOfActor(
            opportunity,
            command.OpportunityId,
            command.OrganizationId,
            command.Actor
        );
        if (!found.HasFollowUp(command.FollowUpId))
            throw new NotFoundException("Follow-up", command.FollowUpId);
        if (found.IsFollowUpCompleted(command.FollowUpId))
            throw new BusinessRuleException(AlreadyCompletedMessage);

        var @event = new FollowUpCompleted(
            found.Id,
            command.OrganizationId,
            command.FollowUpId,
            command.Actor.User,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
