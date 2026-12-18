using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Domain;

/// <summary>
/// A possible sale to a client, led by one salesperson. Rebuilt from its stream, never stored as a document. It holds
/// only what the rules ask about; what people read is in the projection.
/// </summary>
public sealed class Opportunity : IOrganizationDomain
{
    private Opportunity() { }

    public Guid Id { get; private set; }

    public OrganizationId OrganizationId { get; private set; }

    public Guid SalespersonId { get; private set; }

    public OpportunityStage Stage { get; private set; }

    /// <summary>0 while there is no offer.</summary>
    public int LatestOfferVersion { get; private set; }

    public int? AcceptedOfferVersion { get; private set; }

    public static Opportunity Create(OpportunityOpened @event) =>
        new()
        {
            Id = @event.OpportunityId,
            OrganizationId = OrganizationId.From(@event.OrganizationId),
            SalespersonId = @event.Salesperson.Id,
            Stage = OpportunityStage.Lead,
        };

    public void Apply(OpportunityStageChanged @event) => Stage = @event.To;

    public void Apply(OfferDrafted @event) => LatestOfferVersion = @event.Version;

    public void Apply(OfferAccepted @event) => AcceptedOfferVersion = @event.Version;
}
