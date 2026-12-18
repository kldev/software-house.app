using JasperFx.Events.Projections;
using Marten;
using SoftHouse.Sales.Documents;
using SoftHouse.Sales.Events;
using SoftHouse.Sales.Projections;

namespace SoftHouse.Sales.Infrastructure.Configuration;

/// <summary>What clients put in the store. Every index starts with the organization, except those for a piece of a text.</summary>
internal static class ClientsConfiguration
{
    public static void Configure(StoreOptions options)
    {
        options.Events.AddEventType<ClientRegistered>();

        options
            .Schema.For<ClientReservation>()
            .DatabaseSchemaName(SalesModule.Schema)
            .Index(
                r => new
                {
                    r.OrganizationId,
                    r.Kind,
                    r.Key,
                },
                index => index.IsUnique = true
            );

        options
            .Schema.For<ClientContact>()
            .DatabaseSchemaName(SalesModule.Schema)
            .Index(c => new { c.OrganizationId, c.ClientId });

        options.Projections.Snapshot<ClientProjection>(SnapshotLifecycle.Async);
        options
            .Schema.For<ClientProjection>()
            .DatabaseSchemaName(SalesModule.Schema)
            .Index(c => new { c.OrganizationId, c.Name })
            .Index(c => c.Name, index => TrigramIndex.Configure(index, "idx_client_name_trgm"))
            .Index(c => c.TaxId!, index => TrigramIndex.Configure(index, "idx_client_tax_id_trgm"));
    }
}
