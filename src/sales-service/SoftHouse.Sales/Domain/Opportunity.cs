using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Domain;

/// <summary>
/// A possible sale to a client, led by one salesperson. Rebuilt from its stream, never stored as a document. It holds
/// only what the handlers need; what people read is in the projections.
/// </summary>
public sealed class Opportunity : IOrganizationDomain
{
    /// <summary>Every follow-up, and whether it is done.</summary>
    private readonly Dictionary<Guid, bool> _followUps = [];

    private Opportunity() { }

    public Guid Id { get; private set; }

    public OrganizationId OrganizationId { get; private set; }

    /// <summary>What it was opened with. Only the contact person can change later, and no handler asks for them.</summary>
    public OpportunityOpened Opening { get; private set; } = null!;

    public OpportunityStage Stage { get; private set; }

    public OfferDrafted? LatestOffer { get; private set; }

    public OfferDrafted? AcceptedOffer { get; private set; }

    /// <summary>0 while there is no offer.</summary>
    public int LatestOfferVersion => LatestOffer?.Version ?? 0;

    public bool HasFollowUp(Guid followUpId) => _followUps.ContainsKey(followUpId);

    public bool IsFollowUpCompleted(Guid followUpId) => _followUps.GetValueOrDefault(followUpId);

    public static Opportunity Create(OpportunityOpened @event) =>
        new()
        {
            Id = @event.OpportunityId,
            OrganizationId = OrganizationId.From(@event.OrganizationId),
            Opening = @event,
            Stage = OpportunityStage.Lead,
        };

    public void Apply(OpportunityStageChanged @event) => Stage = @event.To;

    public void Apply(OfferDrafted @event) => LatestOffer = @event;

    /// <summary>Only the latest version can be accepted.</summary>
    public void Apply(OfferAccepted _) => AcceptedOffer = LatestOffer;

    public void Apply(OpportunityClosedAsWon _) => Stage = OpportunityStage.Won;

    public void Apply(OpportunityClosedAsLost _) => Stage = OpportunityStage.Lost;

    public void Apply(FollowUpScheduled @event) => _followUps[@event.FollowUpId] = false;

    public void Apply(FollowUpCompleted @event) => _followUps[@event.FollowUpId] = true;
}
