using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using Wolverine.Marten;

namespace SoftHouse.Sales.Application.LoseOpportunity;

public static class LoseOpportunityHandler
{
    /// <summary>Possible even with an accepted offer: a client may still change their mind before we start.</summary>
    [AggregateHandler]
    public static (OpportunityClosedAsLost, Wolverine.Marten.Events) Handle(
        LoseOpportunity command,
        Opportunity? opportunity,
        IClock clock
    )
    {
        var found = SalesAccess.OpportunityToChange(
            opportunity,
            command.OpportunityId,
            command.OrganizationId,
            command.Actor
        );
        var errors = new Errors();
        var reason = errors.Take(LostReason.TryCreate(command.Reason), nameof(command.Reason));
        errors.ThrowIfAny();

        var @event = new OpportunityClosedAsLost(
            found.Id,
            command.OrganizationId,
            reason.Value,
            command.Actor.User,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
