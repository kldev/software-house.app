using Marten;
using Marten.Events;
using Microsoft.EntityFrameworkCore;
using SoftHouse.Hosting.Database;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Reports.ReadModel;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.Timesheets;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;
using SoftHouse.Timesheets.Projections;

namespace SoftHouse.IntegrationTests.Persistence.Reports;

/// <summary>From the events of timesheets to the plain tables of the report, in the real store of Operations.Api.</summary>
public sealed class PersonMonthProjectionTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    private static readonly DateTimeOffset Now = new(2026, 3, 31, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly March = new(2026, 3, 1);
    private static readonly Guid Organization = Guid.NewGuid();
    private static readonly UserRef Dev = new(Guid.NewGuid(), "Dev");
    private static readonly UserRef Pat = new(Guid.NewGuid(), "Pat");
    private static readonly ProjectRef Shop = new(Guid.NewGuid(), "Shop", "Acme");
    private static readonly ProjectRef Portal = new(Guid.NewGuid(), "Portal", "Acme");

    [Fact]
    public async Task Rows_follow_the_events_and_a_rebuild_gives_the_same()
    {
        var connectionString = await infrastructure.CreateDatabaseAsync(
            $"hours_{Guid.NewGuid():N}"
        );
        await using var store = DocumentStore.For(options =>
        {
            HostStore.Configure(options);
            TimesheetsModule.ConfigureMarten(options);
            options.Connection(connectionString);
        });
        await store.Storage.ApplyAllConfiguredChangesToDatabaseAsync();
        using var daemon = await store.BuildProjectionDaemonAsync();
        await daemon.StartAllAsync();
        var month = Guid.NewGuid();
        var rejected = Guid.NewGuid();
        var kept = Entry(Shop, 2, 8);
        var moved = Entry(Shop, 3, 5);
        var mistake = Entry(Portal, 4, 4);

        await AppendAsync(
            store,
            month,
            new TimesheetOpened(month, Organization, Dev, March, Now),
            new TimeEntryLogged(month, Organization, Dev, kept, Now),
            new TimeEntryLogged(month, Organization, Dev, moved, Now),
            new TimeEntryLogged(month, Organization, Dev, mistake, Now),
            new TimesheetSubmitted(month, Organization, Dev, 1, [], Now),
            new TimesheetFullyApproved(month, Organization, Dev, 1, Now)
        );
        await AppendAsync(
            store,
            rejected,
            new TimesheetOpened(rejected, Organization, Pat, March, Now),
            new TimeEntryLogged(rejected, Organization, Pat, Entry(Shop, 2, 7.5m), Now),
            new TimesheetSubmitted(rejected, Organization, Pat, 1, [], Now),
            new TimesheetRejected(rejected, Organization, Pat, 1, Shop, "Too much", Dev, Now)
        );
        Assert.Equal(
            ("Approved", 17m, 17m, "Portal 4/4, Shop 13/13", "2 8, 3 5, 4 4"),
            await ReadAsync(month)
        );
        Assert.Equal(("Rejected", 7.5m, 0m, "Shop 7.5/0", "2 7.5"), await ReadAsync(rejected));

        // In later batches: the rows come back from the tables.
        await AppendAsync(
            store,
            rejected,
            new TimeEntryLogged(rejected, Organization, Pat, Entry(Shop, 5, 1), Now),
            new TimeEntryLogged(rejected, Organization, Pat, Entry(Portal, 6, 2), Now)
        );
        Assert.Equal(
            ("Rejected", 10.5m, 0m, "Portal 2/0, Shop 8.5/0", "2 7.5, 5 1, 6 2"),
            await ReadAsync(rejected)
        );
        await AppendAsync(
            store,
            month,
            new TimesheetCorrectionStarted(month, Organization, Dev, "Not the portal", Now),
            new TimeEntryChanged(month, Organization, Dev, kept with { Hours = 6 }, Now),
            new TimeEntryRemoved(month, Organization, Dev, mistake.Id, Now)
        );
        Assert.Equal(
            ("Correcting", 11m, 17m, "Portal 0/4, Shop 11/13", "2 6, 3 5"),
            await ReadAsync(month)
        );
        await AppendAsync(
            store,
            month,
            new TimeEntryChanged(month, Organization, Dev, moved with { Project = Portal }, Now)
        );
        Assert.Equal(
            ("Correcting", 11m, 17m, "Portal 5/4, Shop 6/13", "2 6, 3 5"),
            await ReadAsync(month)
        );
        await AppendAsync(
            store,
            month,
            new TimeEntryRemoved(month, Organization, Dev, moved.Id, Now),
            new TimesheetSubmitted(month, Organization, Dev, 2, [], Now),
            new TimesheetFullyApproved(month, Organization, Dev, 2, Now)
        );
        var corrected = ("Approved", 6m, 6m, "Shop 6/6", "2 6");
        Assert.Equal(corrected, await ReadAsync(month));

        await daemon.StopAllAsync();
        await daemon.RebuildProjectionAsync<PersonMonthProjection>(CancellationToken.None);
        Assert.Equal(corrected, await ReadAsync(month));
        return;

        // ReSharper disable once AccessToDisposedClosure - runs only inside the test
        async Task<(string, decimal, decimal, string, string)> ReadAsync(Guid id)
        {
            await store.WaitForNonStaleProjectionDataAsync(TimeSpan.FromSeconds(30));
            await using var reports = new PersonMonthDbContext(
                new DbContextOptionsBuilder<PersonMonthDbContext>()
                    .UseNpgsql(connectionString)
                    .Options
            );
            var row = (await reports.Months.AsNoTracking().ToDictionaryAsync(row => row.Id))[id];
            Assert.Equal((Organization, March), (row.OrganizationId, row.Month));
            return (
                row.Status,
                row.BookedHours,
                row.ApprovedHours,
                string.Join(
                    ", ",
                    row.Projects.OrderBy(p => p.ProjectName, StringComparer.Ordinal)
                        .Select(p =>
                            FormattableString.Invariant(
                                $"{p.ProjectName} {p.BookedHours:0.##}/{p.ApprovedHours:0.##}"
                            )
                        )
                ),
                string.Join(
                    ", ",
                    row.Entries.OrderBy(e => e.Day)
                        .Select(e => FormattableString.Invariant($"{e.Day.Day} {e.Hours:0.##}"))
                )
            );
        }
    }

    private static TimeEntry Entry(ProjectRef project, int day, decimal hours) =>
        new(
            Guid.NewGuid(),
            new DateOnly(2026, 3, day),
            project,
            WorkType.Development,
            hours,
            "Basket"
        );

    private static async Task AppendAsync(DocumentStore store, Guid month, params object[] events)
    {
        await using var session = store.LightweightSession();
        session.Events.Append(month, events);
        await session.SaveChangesAsync();
    }
}
