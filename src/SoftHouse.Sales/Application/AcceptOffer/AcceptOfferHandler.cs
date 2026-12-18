using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Sales.Application.AcceptOffer;

public static class AcceptOfferHandler
{
    public const string AlreadyAcceptedMessage =
        "An offer of this opportunity is already accepted.";
    public const string NotLatestMessage = "Only the latest offer version can be accepted.";

    [AggregateHandler]
    public static (OfferAccepted, Wolverine.Marten.Events) Handle(
        AcceptOffer command,
        Opportunity? opportunity,
        IClock clock
    )
    {
        var found = OrganizationAccess.Found(
            opportunity,
            OrganizationId.From(command.OrganizationId),
            "Opportunity",
            command.OpportunityId
        );
        SalesAccess.RequireMayChange(found, command.Actor);
        if (command.OfferVersion < 1 || command.OfferVersion > found.LatestOfferVersion)
            throw new NotFoundException($"Offer version {command.OfferVersion} was not found.");
        if (found.AcceptedOfferVersion is not null)
            throw new BusinessRuleException(AlreadyAcceptedMessage);
        if (command.OfferVersion != found.LatestOfferVersion)
            throw new BusinessRuleException(NotLatestMessage);

        var @event = new OfferAccepted(
            found.Id,
            command.OrganizationId,
            command.OfferVersion,
            command.Actor.User,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
