using Marten;
using Marten.Events;
using Microsoft.EntityFrameworkCore;
using SoftHouse.Delivery;
using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.Delivery.Projections;
using SoftHouse.Hosting.Database;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Reports.ReadModel;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.IntegrationTests.Persistence.Reports;

/// <summary>From the events of projects to the plain tables of the report, in the real store of Operations.Api.</summary>
public sealed class ProjectBudgetProjectionTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    private static readonly DateTimeOffset Sold = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Organization = Guid.NewGuid();
    private static readonly UserRef Pat = new(Guid.NewGuid(), "Pat");

    [Fact]
    public async Task Rows_follow_the_events_and_a_rebuild_gives_the_same()
    {
        var connectionString = await infrastructure.CreateDatabaseAsync(
            $"reports_{Guid.NewGuid():N}"
        );
        await using var store = DocumentStore.For(options =>
        {
            HostStore.Configure(options);
            DeliveryModule.ConfigureMarten(options);
            options.Connection(connectionString);
        });
        await store.Storage.ApplyAllConfiguredChangesToDatabaseAsync();
        using var daemon = await store.BuildProjectionDaemonAsync();
        await daemon.StartAllAsync();
        var hourly = Guid.NewGuid();
        var fixedPrice = Guid.NewGuid();
        var cancelled = Guid.NewGuid();

        await AppendAsync(
            store,
            hourly,
            Planned(hourly, PricingModel.TimeAndMaterials, 44_400, 180, 140),
            new ProjectStarted(hourly, Organization, Pat, Sold.AddDays(1)),
            Hours(hourly, new BookedHours(WorkType.Development, 160))
        );
        await AppendAsync(
            store,
            fixedPrice,
            Planned(fixedPrice, PricingModel.FixedPrice, 60_000, null, null),
            Hours(fixedPrice, new BookedHours(WorkType.Testing, 26))
        );
        await AppendAsync(
            store,
            cancelled,
            Planned(cancelled, PricingModel.FixedPrice, 10_000, null, null),
            new ProjectCancelled(cancelled, Organization, "No money", Pat, Sold.AddDays(2))
        );
        await store.WaitForNonStaleProjectionDataAsync(TimeSpan.FromSeconds(30));
        // In a later batch: the row and its lines come back from the tables. Design was never sold.
        await AppendAsync(
            store,
            hourly,
            Hours(
                hourly,
                new BookedHours(WorkType.Development, 50),
                new BookedHours(WorkType.Design, 5.5m)
            ),
            new ProjectClosed(hourly, Organization, Pat, Sold.AddDays(90))
        );
        await store.WaitForNonStaleProjectionDataAsync(TimeSpan.FromSeconds(30));

        await AssertRowsAsync(connectionString, hourly, fixedPrice, cancelled);
        await daemon.StopAllAsync();
        await daemon.RebuildProjectionAsync<ProjectBudgetProjection>(CancellationToken.None);
        await AssertRowsAsync(connectionString, hourly, fixedPrice, cancelled);
    }

    private static async Task AssertRowsAsync(
        string connectionString,
        Guid hourly,
        Guid fixedPrice,
        Guid cancelled
    )
    {
        await using var reports = new ProjectBudgetDbContext(
            new DbContextOptionsBuilder<ProjectBudgetDbContext>()
                .UseNpgsql(connectionString)
                .Options
        );
        var rows = await reports.Projects.AsNoTracking().ToDictionaryAsync(row => row.Id);
        Assert.Equal(3, rows.Count);
        Assert.Equal(
            ("Cancelled", (DateTimeOffset?)null),
            (rows[cancelled].Status, rows[cancelled].ClosedAt)
        );

        var first = rows[hourly];
        Assert.Equal(Organization, first.OrganizationId);
        Assert.Equal(
            ("Online shop", "Acme", "Closed", "TimeAndMaterials", "PLN"),
            (first.Name, first.ClientName, first.Status, first.PricingModel, first.Currency)
        );
        Assert.Equal(
            (260m, 215.5m, 82.9m, 44_400m, 37_800m),
            (first.BudgetHours, first.UsedHours, first.UsedPercent, first.Value, first.UsedValue)
        );
        Assert.Equal(
            (Sold, Sold.AddDays(1), Sold.AddDays(90)),
            (first.PlannedAt, first.StartedAt, first.ClosedAt)
        );
        Assert.Equal(
            [
                ("Design", 0m, null, 5.5m),
                ("Development", 200m, 180m, 210m),
                ("Testing", 60m, 140m, 0m),
            ],
            first
                .Lines.OrderBy(line => line.WorkType, StringComparer.Ordinal)
                .Select(line => (line.WorkType, line.BudgetHours, line.HourlyRate, line.UsedHours))
        );

        var second = rows[fixedPrice];
        Assert.Equal(("Planned", "FixedPrice"), (second.Status, second.PricingModel));
        Assert.Equal(
            (26m, 10m, 60_000m, (decimal?)null),
            (second.UsedHours, second.UsedPercent, second.Value, second.UsedValue)
        );
    }

    private static async Task AppendAsync(DocumentStore store, Guid project, params object[] events)
    {
        await using var session = store.LightweightSession();
        session.Events.Append(project, events);
        await session.SaveChangesAsync();
    }

    private static ProjectPlanned Planned(
        Guid id,
        PricingModel pricingModel,
        decimal value,
        decimal? developmentRate,
        decimal? testingRate
    ) =>
        new(
            id,
            Organization,
            id,
            "Online shop",
            new ClientRef(Guid.NewGuid(), "Acme"),
            new UserRef(Guid.NewGuid(), "Seller"),
            pricingModel,
            [
                new BudgetLine(WorkType.Development, 200, developmentRate),
                new BudgetLine(WorkType.Testing, 60, testingRate),
            ],
            pricingModel == PricingModel.FixedPrice ? value : null,
            Currency.PLN,
            value,
            null,
            Sold
        );

    private static HoursBooked Hours(Guid project, params BookedHours[] lines) =>
        new(project, Organization, Guid.NewGuid(), 1, Pat, new DateOnly(2026, 3, 1), lines, Sold);
}
