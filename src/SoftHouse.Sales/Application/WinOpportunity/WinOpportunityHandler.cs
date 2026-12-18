using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Contracts;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using Wolverine;
using Wolverine.Marten;

namespace SoftHouse.Sales.Application.WinOpportunity;

public static class WinOpportunityHandler
{
    public const string NoAcceptedOfferMessage =
        "An opportunity is won only with an accepted offer.";

    /// <summary>
    /// The message leaves through the outbox: it is stored in the transaction that closes the opportunity, so there is
    /// never one without the other.
    /// </summary>
    [AggregateHandler]
    public static async Task<(
        OpportunityClosedAsWon,
        Wolverine.Marten.Events,
        OutgoingMessages
    )> HandleAsync(
        WinOpportunity command,
        Opportunity? opportunity,
        IClientSnapshots clients,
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
        var offer = found.AcceptedOffer ?? throw new BusinessRuleException(NoAcceptedOfferMessage);
        var opening = found.Opening;
        var client = await SalesAccess.ClientAsync(
            clients,
            opening.Client.Id,
            found.OrganizationId,
            ct
        );

        var @event = new OpportunityClosedAsWon(
            found.Id,
            command.OrganizationId,
            offer.Version,
            command.Actor.User,
            clock.UtcNow
        );
        var message = new OpportunityWon(
            found.Id,
            command.OrganizationId,
            opening.Title,
            client,
            opening.Salesperson,
            offer.Version,
            offer.PricingModel,
            [.. offer.Lines.Select(l => new WonOfferLine(l.WorkType, l.Hours, l.HourlyRate))],
            offer.FixedAmount,
            offer.Currency,
            offer.Total,
            opening.PlannedStart,
            @event.OccurredAt
        );
        return (@event, [@event], [message]);
    }
}
