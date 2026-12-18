using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.AcceptOffer;
using SoftHouse.Sales.Application.ChangeOpportunityStage;
using SoftHouse.Sales.Application.CompleteFollowUp;
using SoftHouse.Sales.Application.DraftOffer;
using SoftHouse.Sales.Application.LoseOpportunity;
using SoftHouse.Sales.Application.ScheduleFollowUp;
using SoftHouse.Sales.Application.WinOpportunity;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.Seed;
using SoftHouse.SharedKernel;
using Wolverine;

namespace SoftHouse.Sales.Seed;

/// <summary>
/// One opportunity as its salesperson works on it. Every step is the module's own command, so the seed obeys the same
/// rules as people do, at a moment so many days ago.
/// </summary>
internal sealed class DemoDeal(
    IMessageBus bus,
    OpportunityOpened opened,
    SalesActor seller,
    DateTimeOffset now,
    CancellationToken ct
)
{
    private readonly Guid _id = opened.OpportunityId;
    private readonly Guid _organizationId = opened.OrganizationId;
    private OpportunityStage _stage = OpportunityStage.Lead;
    private int _version;

    public async Task MoveAsync(int daysAgo, OpportunityStage to)
    {
        await AtAsync<OpportunityStageChanged>(
            daysAgo,
            new ChangeOpportunityStage(_id, _organizationId, _stage, to, seller)
        );
        _stage = to;
    }

    /// <summary>The next version of the offer, in the opportunity's currency; time and materials without an amount.</summary>
    public async Task OfferAsync(int daysAgo, decimal? fixedAmount, params OfferLineInput[] lines)
    {
        var drafted = await AtAsync<OfferDrafted>(
            daysAgo,
            new DraftOffer(
                _id,
                _organizationId,
                _version,
                fixedAmount is null ? PricingModel.TimeAndMaterials : PricingModel.FixedPrice,
                lines,
                fixedAmount,
                opened.Currency,
                seller
            )
        );
        _version = drafted.Version;
    }

    public async Task<Guid> FollowUpAsync(
        int daysAgo,
        FollowUpKind kind,
        int dueInDays,
        string note
    )
    {
        var scheduled = await AtAsync<FollowUpScheduled>(
            daysAgo,
            new ScheduleFollowUp(_id, _organizationId, kind, now.AddDays(dueInDays), note, seller)
        );
        return scheduled.FollowUpId;
    }

    public Task CompleteAsync(int daysAgo, Guid followUpId) =>
        AtAsync<FollowUpCompleted>(
            daysAgo,
            new CompleteFollowUp(_id, _organizationId, followUpId, seller)
        );

    /// <summary>The client accepts the latest offer, the deal is closed, and Operations takes the story over.</summary>
    public async Task WinAsync(int daysAgo, DeliveryCourse course)
    {
        await AtAsync<OfferAccepted>(
            daysAgo,
            new AcceptOffer(_id, _organizationId, _version, seller)
        );
        var won = await AtAsync<OpportunityClosedAsWon>(
            daysAgo,
            new WinOpportunity(_id, _organizationId, seller)
        );
        await bus.PublishAsync(new DemoSaleWon(_id, _organizationId, course, won.OccurredAt));
    }

    public Task LoseAsync(int daysAgo, string reason) =>
        AtAsync<OpportunityClosedAsLost>(
            daysAgo,
            new LoseOpportunity(_id, _organizationId, reason, seller)
        );

    private async Task<TEvent> AtAsync<TEvent>(int daysAgo, object command)
    {
        using (SeedClock.At(now.AddDays(-daysAgo)))
            return await bus.InvokeAsync<TEvent>(command, ct);
    }
}
