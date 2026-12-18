using SoftHouse.ApiClient.Operations.Models;
using SoftHouse.Web.Common;
using SoftHouse.Web.Features.Timesheets;

namespace SoftHouse.Web.Tests;

public sealed class MonthSheetTests
{
    private static readonly DateOnly December = new(2026, 12, 1);
    private static readonly DateOnly Today = new(2026, 12, 18);

    private static readonly ProjectRef Shop = Project("Shop");
    private static readonly ProjectRef App = Project("App");

    [Fact]
    public void Every_kind_of_work_that_can_be_booked_has_a_row()
    {
        var sheet = Sheet(
            [],
            On(Shop, Period([WorkType.Testing, WorkType.Development], 1)),
            On(App, Period([WorkType.Design], 1, 5), Period([WorkType.Design], 10))
        );

        Assert.Equal(31, sheet.Days.Count);
        Assert.Equal(
            [("App", WorkType.Design), ("Shop", WorkType.Development), ("Shop", WorkType.Testing)],
            sheet.Rows.Select(row => (row.ProjectName, row.WorkType))
        );
    }

    [Fact]
    public void Booked_hours_have_a_row_also_when_nothing_more_can_be_booked()
    {
        var sheet = Sheet([Entry(Shop, 2, 8)]);

        var row = Assert.Single(sheet.Rows);
        Assert.Equal(8, sheet.Hours(row, December.AddDays(1)));
        Assert.False(sheet.CanBook(row, December.AddDays(1)));
    }

    [Fact]
    public void Hours_add_up_by_day_and_by_row()
    {
        var sheet = Sheet([
            Entry(Shop, 2, 4),
            Entry(Shop, 2, 1.25m),
            Entry(App, 2, 2),
            Entry(Shop, 3, 8),
        ]);
        var shop = sheet.Rows.Single(row => row.ProjectId == Shop.Id);

        Assert.Equal(2, sheet.Entries(shop, December.AddDays(1)).Count);
        Assert.Equal(5.25m, sheet.Hours(shop, December.AddDays(1)));
        Assert.Equal(7.25m, sheet.Hours(December.AddDays(1)));
        Assert.Equal(13.25m, sheet.Hours(shop));
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    [InlineData(15, true)]
    [InlineData(16, false)]
    public void Only_days_on_the_team_can_be_booked(int day, bool expected)
    {
        var sheet = Sheet([], On(Shop, Period([WorkType.Development], 10, 15)));

        Assert.Equal(expected, sheet.CanBook(sheet.Rows[0], December.AddDays(day - 1)));
    }

    [Fact]
    public void Days_to_come_cannot_be_booked()
    {
        var sheet = Sheet([], On(Shop, Period([WorkType.Development], 1)));

        Assert.True(sheet.CanBook(sheet.Rows[0], Today));
        Assert.False(sheet.CanBook(sheet.Rows[0], Today.AddDays(1)));
    }

    [Theory]
    [InlineData(TimesheetStatus.Open, true)]
    [InlineData(TimesheetStatus.Rejected, true)]
    [InlineData(TimesheetStatus.Correcting, true)]
    [InlineData(TimesheetStatus.Submitted, false)]
    [InlineData(TimesheetStatus.Approved, false)]
    public void A_month_that_was_sent_is_closed(TimesheetStatus status, bool expected)
    {
        var sheet = new MonthSheet(
            December,
            new TimesheetDetails { Status = status, Entries = [Entry(Shop, 2, 8)] },
            [On(Shop, Period([WorkType.Development], 1))],
            Today
        );

        Assert.Equal(expected, sheet.CanBook(sheet.Rows[0], Today));
        Assert.Equal(expected, sheet.CanBeSent);
    }

    [Fact]
    public void An_empty_month_cannot_be_sent() => Assert.False(Sheet([]).CanBeSent);

    [Fact]
    public void A_correction_may_take_away_all_the_hours()
    {
        var details = new TimesheetDetails
        {
            Status = TimesheetStatus.Correcting,
            Entries = [],
            Correction = new Correction { Reason = "Another month" },
        };

        Assert.True(new MonthSheet(December, details, [], Today).CanBeSent);
    }

    private static MonthSheet Sheet(List<TimeEntry> entries, params BookableProject[] bookable) =>
        new(
            December,
            new TimesheetDetails { Status = TimesheetStatus.Open, Entries = entries },
            bookable,
            Today
        );

    private static ProjectRef Project(string name) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            ClientName = "Acme",
        };

    private static BookableProject On(ProjectRef project, params BookablePeriod[] periods) =>
        new() { Project = project, Periods = [.. periods] };

    private static BookablePeriod Period(WorkType[] workTypes, int from, int? to = null) =>
        new()
        {
            WorkTypes = [.. workTypes.Select(workType => (WorkType?)workType)],
            From = December.AddDays(from - 1).ToDate(),
            To = to is { } last ? December.AddDays(last - 1).ToDate() : null,
        };

    private static TimeEntry Entry(ProjectRef project, int day, decimal hours) =>
        new()
        {
            Id = Guid.NewGuid(),
            Project = project,
            WorkType = WorkType.Development,
            Day = December.AddDays(day - 1).ToDate(),
            Hours = hours,
        };
}
