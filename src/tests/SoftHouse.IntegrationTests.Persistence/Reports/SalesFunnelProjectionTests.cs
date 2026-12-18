using Marten;
using Marten.Events;
using Microsoft.EntityFrameworkCore;
using SoftHouse.Hosting.Database;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Sales;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.Sales.Projections;
using SoftHouse.Sales.Reports.ReadModel;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.IntegrationTests.Persistence.Reports;

/// <summary>From the events of opportunities to the plain table of the report, in the real store of Sales.Api.</summary>
public sealed class SalesFunnelProjectionTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    private static readonly DateTimeOffset Opened = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Organization = Guid.NewGuid();
    private static readonly UserRef Sam = new(Guid.NewGuid(), "Sam");

    [Fact]
    public async Task Rows_follow_the_events_and_a_rebuild_gives_the_same()
    {
        var connectionString = await infrastructure.CreateDatabaseAsync(
            $"funnel_{Guid.NewGuid():N}"
        );
        await using var store = DocumentStore.For(options =>
        {
            HostStore.Configure(options);
            SalesModule.ConfigureMarten(options);
            options.Connection(connectionString);
        });
        await store.Storage.ApplyAllConfiguredChangesToDatabaseAsync();
        using var daemon = await store.BuildProjectionDaemonAsync();
        await daemon.StartAllAsync();
        var won = Guid.NewGuid();
        var lost = Guid.NewGuid();
        var lead = Guid.NewGuid();

        await AppendAsync(
            store,
            won,
            NewOpportunity(won),
            Moved(won, OpportunityStage.Lead, OpportunityStage.Negotiation),
            Offer(won, 1, 50_000, Currency.PLN)
        );
        await AppendAsync(
            store,
            lost,
            NewOpportunity(lost),
            Moved(lost, OpportunityStage.Lead, OpportunityStage.Proposal),
            Moved(lost, OpportunityStage.Proposal, OpportunityStage.Qualified)
        );
        // Stored before opportunities had titles.
        await AppendAsync(store, lead, NewOpportunity(lead) with { Title = null! });
        await store.WaitForNonStaleProjectionDataAsync(TimeSpan.FromSeconds(30));
        // In a later batch: the rows come back from the table.
        await AppendAsync(
            store,
            won,
            Offer(won, 2, 12_000, Currency.EUR),
            new OpportunityClosedAsWon(won, Organization, 2, Sam, Opened.AddDays(30))
        );
        await AppendAsync(
            store,
            lost,
            new OpportunityClosedAsLost(lost, Organization, "No money", Sam, Opened.AddDays(9))
        );
        await store.WaitForNonStaleProjectionDataAsync(TimeSpan.FromSeconds(30));

        await AssertRowsAsync(connectionString, won, lost, lead);
        await daemon.StopAllAsync();
        await daemon.RebuildProjectionAsync<SalesFunnelProjection>(CancellationToken.None);
        await AssertRowsAsync(connectionString, won, lost, lead);
    }

    private static async Task AssertRowsAsync(
        string connectionString,
        Guid won,
        Guid lost,
        Guid lead
    )
    {
        await using var reports = new SalesFunnelDbContext(
            new DbContextOptionsBuilder<SalesFunnelDbContext>().UseNpgsql(connectionString).Options
        );
        var rows = await reports.Opportunities.AsNoTracking().ToDictionaryAsync(row => row.Id);
        Assert.Equal(3, rows.Count);
        Assert.Equal(
            (Organization, "Online shop", "Acme", "Sam", Opened),
            (
                rows[won].OrganizationId,
                rows[won].Title,
                rows[won].ClientName,
                rows[won].Salesperson,
                rows[won].OpenedAt
            )
        );
        Assert.Equal(("Won", "Won", 12_000m, "EUR", Opened.AddDays(30)), StateOf(rows[won]));
        Assert.Equal(("Lost", "Proposal", 40_000m, "PLN", Opened.AddDays(9)), StateOf(rows[lost]));
        Assert.Equal(("Lead", "Lead", 40_000m, "PLN", null), StateOf(rows[lead]));
        Assert.Equal("", rows[lead].Title);
    }

    private static (string, string, decimal, string, DateTimeOffset?) StateOf(SalesFunnelRow row) =>
        (row.Stage, row.FurthestStage, row.Value, row.Currency, row.ClosedAt);

    private static async Task AppendAsync(
        DocumentStore store,
        Guid opportunity,
        params object[] events
    )
    {
        await using var session = store.LightweightSession();
        session.Events.Append(opportunity, events);
        await session.SaveChangesAsync();
    }

    private static OpportunityOpened NewOpportunity(Guid id) =>
        new(
            id,
            Organization,
            "Online shop",
            new ClientRef(Guid.NewGuid(), "Acme"),
            Sam,
            ServiceKind.WebApplication,
            40_000,
            Currency.PLN,
            null,
            Opened
        );

    private static OpportunityStageChanged Moved(
        Guid id,
        OpportunityStage from,
        OpportunityStage to
    ) => new(id, Organization, from, to, Sam, Opened.AddDays(1));

    private static OfferDrafted Offer(Guid id, int version, decimal total, Currency currency) =>
        new(
            id,
            Organization,
            version,
            PricingModel.FixedPrice,
            [],
            total,
            currency,
            total,
            Sam,
            Opened.AddDays(2)
        );
}
