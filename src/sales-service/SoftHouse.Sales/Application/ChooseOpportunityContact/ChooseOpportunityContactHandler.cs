using Marten;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Sales.Application.ChooseOpportunityContact;

public static class ChooseOpportunityContactHandler
{
    [AggregateHandler]
    public static async Task<(OpportunityContactChosen, Wolverine.Marten.Events)> HandleAsync(
        ChooseOpportunityContact command,
        Opportunity? opportunity,
        IDocumentSession session,
        IClock clock,
        CancellationToken ct
    )
    {
        var found = SalesAccess.OpportunityToChange(
            opportunity,
            command.OpportunityId,
            command.OrganizationId,
            command.Actor
        );
        if (command.ContactId is { } contactId)
            await SalesAccess.ContactAsync(
                session,
                contactId,
                found.Opening.Client.Id,
                found.OrganizationId,
                ct
            );

        var @event = new OpportunityContactChosen(
            found.Id,
            command.OrganizationId,
            command.ContactId,
            command.Actor.User,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
