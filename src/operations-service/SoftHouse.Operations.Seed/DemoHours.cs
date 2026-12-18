using Marten;
using SoftHouse.Seed;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.Timesheets.Application;
using SoftHouse.Timesheets.Application.ApproveProjectHours;
using SoftHouse.Timesheets.Application.LogTime;
using SoftHouse.Timesheets.Application.SubmitTimesheet;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;
using SoftHouse.Timesheets.Projections;
using Wolverine;

namespace SoftHouse.Operations.Seed;

/// <summary>
/// The hours of the team. Past months are sent and approved, except the developer's last one, which still waits for the
/// manager; the current month is open.
/// </summary>
internal sealed class DemoHours(
    IMessageBus bus,
    IQuerySession session,
    DemoSalesWon story,
    IReadOnlyDictionary<Guid, UserRef> people,
    CancellationToken ct
)
{
    /// <summary>Who books what on which project; without a <c>Day</c>, on every working day.</summary>
    private static readonly Habit[] Habits =
    [
        new(
            DeliveryCourse.Finished,
            DemoPeople.Dev,
            WorkType.Development,
            3.5m,
            null,
            "Calendar and booking form"
        ),
        new(
            DeliveryCourse.Finished,
            DemoPeople.Pat,
            WorkType.ProjectManagement,
            2,
            DayOfWeek.Monday,
            "Weekly call with the client"
        ),
        new(
            DeliveryCourse.Running,
            DemoPeople.Dev,
            WorkType.Development,
            2.25m,
            null,
            "Product pages and basket"
        ),
        new(
            DeliveryCourse.Running,
            DemoPeople.Tess,
            WorkType.Testing,
            3,
            DayOfWeek.Friday,
            "Regression tests of the release"
        ),
        new(
            DeliveryCourse.OnHold,
            DemoPeople.Dev,
            WorkType.Development,
            2,
            null,
            "List and map of deliveries"
        ),
        new(
            DeliveryCourse.OnHold,
            DemoPeople.Tess,
            WorkType.Design,
            3,
            null,
            "Screens of the driver app"
        ),
    ];

    private readonly DateOnly _thisMonth = FirstOf(DateOnly.FromDateTime(story.ToldAt.UtcDateTime));

    public async Task BookAsync()
    {
        var months = story
            .Sales.SelectMany(EntriesOn)
            .GroupBy(entry => (Month: FirstOf(entry.Day), entry.Person))
            .OrderBy(month => month.Key.Month);
        foreach (var month in months)
            await PlayAsync(people[month.Key.Person], month.Key.Month, month);
    }

    private IEnumerable<Entry> EntriesOn(DemoSale sale)
    {
        var (first, last) = DemoDelivery.WorkingPeriod(sale, story.ToldAt);
        return from habit in Habits
            where habit.Course == sale.Course
            from offset in Enumerable.Range(0, Math.Max(0, last.DayNumber - first.DayNumber + 1))
            let day = first.AddDays(offset)
            where
                habit.Day is null
                    ? day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
                    : day.DayOfWeek == habit.Day
            select new Entry(
                habit.Person,
                day,
                sale.OpportunityId,
                habit.WorkType,
                habit.Hours,
                habit.Description
            );
    }

    private async Task PlayAsync(UserRef person, DateOnly month, IEnumerable<Entry> entries)
    {
        var timesheet = await TimesheetAsync(person, month);
        if (timesheet is null or { Status: TimesheetStatus.Open })
        {
            foreach (var entry in entries.OrderBy(entry => entry.Day))
                if (timesheet is null || !timesheet.Entries.Any(entry.IsSameAs))
                    await AtAsync<TimeEntryLogged>(
                        entry.Day,
                        17,
                        new LogTime(
                            story.OrganizationId,
                            person,
                            new TimeEntryInput(
                                entry.ProjectId,
                                entry.Day,
                                entry.WorkType,
                                entry.Hours,
                                entry.Description
                            )
                        )
                    );
            if (month == _thisMonth)
                return;

            await AtAsync<TimesheetSubmitted>(
                month.AddMonths(1),
                8,
                new SubmitTimesheet(story.OrganizationId, person, month)
            );
            timesheet = await TimesheetAsync(person, month);
        }

        if (
            timesheet is not { Status: TimesheetStatus.Submitted }
            || (person.Id == DemoPeople.Dev && month == _thisMonth.AddMonths(-1))
        )
            return;

        foreach (var part in timesheet.Projects.Where(part => part.ApprovedBy is null))
            await AtAsync<ProjectHoursApproved>(
                month.AddMonths(1).AddDays(1),
                10,
                new ApproveProjectHours(
                    new Decision(
                        timesheet.Id,
                        part.Project.Id,
                        story.OrganizationId,
                        timesheet.Submission,
                        people[DemoPeople.Pat]
                    )
                )
            );
    }

    private Task<TimesheetDetails?> TimesheetAsync(UserRef person, DateOnly month) =>
        session.Events.AggregateStreamAsync<TimesheetDetails>(
            TimesheetId.For(story.OrganizationId, person.Id, month),
            token: ct
        );

    /// <summary>Never later than the story is told: on the first day of a month the approval would be tomorrow.</summary>
    private async Task AtAsync<TEvent>(DateOnly day, int hour, object command)
    {
        var moment = new DateTimeOffset(day, new TimeOnly(hour, 0), TimeSpan.Zero);
        using (SeedClock.At(moment < story.ToldAt ? moment : story.ToldAt))
            await bus.InvokeAsync<TEvent>(command, ct);
    }

    private static DateOnly FirstOf(DateOnly day) => new(day.Year, day.Month, 1);

    private sealed record Habit(
        DeliveryCourse Course,
        Guid Person,
        WorkType WorkType,
        decimal Hours,
        DayOfWeek? Day,
        string Description
    );

    private sealed record Entry(
        Guid Person,
        DateOnly Day,
        Guid ProjectId,
        WorkType WorkType,
        decimal Hours,
        string Description
    )
    {
        public bool IsSameAs(TimeEntry booked) =>
            (booked.Day, booked.Project.Id, booked.WorkType) == (Day, ProjectId, WorkType);
    }
}
