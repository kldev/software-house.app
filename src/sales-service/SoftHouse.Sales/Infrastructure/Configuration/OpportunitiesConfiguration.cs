using JasperFx.Events.Projections;
using Marten;
using Marten.EntityFrameworkCore;
using SoftHouse.Sales.Events;
using SoftHouse.Sales.Projections;

namespace SoftHouse.Sales.Infrastructure.Configuration;

/// <summary>What opportunities put in the store. Every index starts with the organization, except those for a piece of a text.</summary>
internal static class OpportunitiesConfiguration
{
    public static void Configure(StoreOptions options)
    {
        options.Events.AddEventType<OpportunityOpened>();
        options.Events.AddEventType<OpportunityContactChosen>();
        options.Events.AddEventType<OpportunityStageChanged>();
        options.Events.AddEventType<OfferDrafted>();
        options.Events.AddEventType<OfferAccepted>();
        options.Events.AddEventType<OpportunityClosedAsWon>();
        options.Events.AddEventType<OpportunityClosedAsLost>();
        options.Events.AddEventType<FollowUpScheduled>();
        options.Events.AddEventType<FollowUpCompleted>();

        options.Projections.Snapshot<OpportunityProjection>(SnapshotLifecycle.Async);
        // One per filter of the list.
        options
            .Schema.For<OpportunityProjection>()
            .DatabaseSchemaName(SalesModule.Schema)
            .Index(o => new { o.OrganizationId, o.Stage })
            .Index(
                o => new { o.OrganizationId, o.Salesperson.Id },
                index => index.Name = "idx_opportunity_salesperson"
            )
            .Index(
                o => new { o.OrganizationId, o.Client.Id },
                index => index.Name = "idx_opportunity_client"
            )
            .Index(
                o => o.Title,
                index => TrigramIndex.Configure(index, "idx_opportunity_title_trgm")
            )
            .Index(
                o => o.Client.Name,
                index => TrigramIndex.Configure(index, "idx_opportunity_client_name_trgm")
            );

        options.Add(new SalesFunnelProjection(), ProjectionLifecycle.Async);
    }
}
