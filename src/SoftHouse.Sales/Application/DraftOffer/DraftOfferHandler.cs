using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Sales.Application.DraftOffer;

public static class DraftOfferHandler
{
    public const string AlreadyAcceptedMessage =
        "An offer of this opportunity is already accepted; it can no longer change.";

    public static string NewerVersionMessage(int latest) =>
        $"The latest offer version is {latest} now. Read it again and retry.";

    [AggregateHandler]
    public static (OfferDrafted, Wolverine.Marten.Events) Handle(
        DraftOffer command,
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
        var terms = OfferTerms.Create(
            command.PricingModel,
            command.Lines,
            command.FixedAmount,
            command.Currency
        );
        if (found.AcceptedOfferVersion is not null)
            throw new BusinessRuleException(AlreadyAcceptedMessage);
        if (found.LatestOfferVersion != command.PreviousVersion.GetValueOrDefault())
            throw new ConflictException(NewerVersionMessage(found.LatestOfferVersion));

        var @event = new OfferDrafted(
            found.Id,
            command.OrganizationId,
            found.LatestOfferVersion + 1,
            terms.PricingModel,
            terms.Lines,
            terms.FixedAmount,
            terms.Currency.Code,
            terms.Total,
            command.Actor.User,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
