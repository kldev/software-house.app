using NSubstitute;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using SoftHouse.Timesheets.Application;
using SoftHouse.Timesheets.Application.ChangeTimeEntry;
using SoftHouse.Timesheets.Application.LogTime;
using SoftHouse.Timesheets.Application.RemoveTimeEntry;
using SoftHouse.Timesheets.Domain.ValueObjects;
using SoftHouse.Timesheets.Events;

namespace SoftHouse.Timesheets.Domain.Tests;

public sealed class TimeEntryHandlersTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 20, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly Guid Organization = Guid.NewGuid();
    private static readonly UserRef Dev = new(Guid.NewGuid(), "Dev");

    /// <summary>The person is on its team from 2 to 18 March.</summary>
    private static readonly ProjectSnapshot Shop = new(
        Guid.NewGuid(),
        "Online shop",
        "Acme",
        PricingModel.TimeAndMaterials,
        ProjectSnapshotStatus.Active
    )
    {
        Members =
        [
            new ProjectMemberSnapshot(
                Dev.Id,
                [WorkType.Development, WorkType.Testing],
                new DateOnly(2026, 3, 2),
                new DateOnly(2026, 3, 18)
            ),
        ],
    };

    private static readonly TimeEntryInput Valid = new(
        Shop.Id,
        new DateOnly(2026, 3, 10),
        WorkType.Development,
        7.5m,
        " Basket "
    );

    private readonly IProjectSnapshotRepository _projects =
        Substitute.For<IProjectSnapshotRepository>();

    private Timesheet? _timesheet;

    public TimeEntryHandlersTests() => Knows(Shop);

    [Fact]
    public async Task The_first_entry_opens_the_month()
    {
        var command = new LogTime(Organization, Dev, Valid);

        var (reply, stored) = await HandleAsync(command);

        Assert.Equal(
            new TimeEntryLogged(
                command.TimesheetId,
                Organization,
                Dev,
                new TimeEntry(
                    reply.Entry.Id,
                    new DateOnly(2026, 3, 10),
                    new ProjectRef(Shop.Id, "Online shop", "Acme"),
                    WorkType.Development,
                    7.5m,
                    "Basket"
                ),
                Clock.UtcNow
            ),
            reply
        );
        Assert.Equal(
            [
                new TimesheetOpened(
                    command.TimesheetId,
                    Organization,
                    Dev,
                    new DateOnly(2026, 3, 1),
                    Clock.UtcNow
                ),
                reply,
            ],
            stored
        );
    }

    [Fact]
    public async Task The_next_one_only_adds_to_it()
    {
        await LogAsync(Valid);

        var (reply, stored) = await HandleAsync(new LogTime(Organization, Dev, Valid));

        Assert.Same(reply, Assert.Single(stored));
    }

    [Fact]
    public void A_month_of_a_person_has_one_id()
    {
        var id = TimesheetId.For(Organization, Dev.Id, new DateOnly(2026, 3, 1));

        Assert.Equal(id, TimesheetId.For(Organization, Dev.Id, new DateOnly(2026, 3, 31)));
        Assert.NotEqual(id, TimesheetId.For(Organization, Dev.Id, new DateOnly(2026, 4, 1)));
        Assert.NotEqual(id, TimesheetId.For(Organization, Dev.Id, new DateOnly(2025, 3, 1)));
        Assert.NotEqual(
            id,
            TimesheetId.For(Organization, Guid.NewGuid(), new DateOnly(2026, 3, 1))
        );
        Assert.NotEqual(id, TimesheetId.For(Guid.NewGuid(), Dev.Id, new DateOnly(2026, 3, 1)));
    }

    [Fact]
    public async Task Every_error_names_the_field_of_the_form()
    {
        var empty = await Assert.ThrowsAsync<ValidationException>(() =>
            LogAsync(new TimeEntryInput(null, null, null, null, null))
        );
        Assert.Equal(
            ["projectId", "day", "workType", "hours", "description"],
            empty.FieldErrors?.Keys
        );

        await LogAsync(Valid with { Hours = 20 });
        var tooMany = await Assert.ThrowsAsync<ValidationException>(() =>
            LogAsync(Valid with { Hours = 5, WorkType = WorkType.Design })
        );
        Assert.Equal(["workType", "hours"], tooMany.FieldErrors?.Keys);
    }

    /// <summary>Stored months are found by it: if this fails, the rule changed and they are lost.</summary>
    [Fact]
    public void The_id_of_a_month_never_changes() =>
        Assert.Equal(
            Guid.Parse("ab50348d-dc97-8e8d-ba50-31db0afacecb"),
            TimesheetId.For(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                new DateOnly(2026, 3, 1)
            )
        );

    [Fact]
    public async Task Every_invalid_field_is_reported_at_once()
    {
        Assert.Equal(
            [
                TimeEntryRules.ProjectRequiredMessage,
                TimeEntryRules.DayRequiredMessage,
                TimeEntryRules.WorkTypeMessage,
                TimeEntryRules.HoursMessage,
                EntryDescription.RequiredMessage,
            ],
            await ErrorsAsync(new TimeEntryInput(null, null, null, null, null))
        );
        Assert.Equal(
            [TimeEntryRules.FutureDayMessage, EntryDescription.TooLongMessage],
            await ErrorsAsync(
                Valid with
                {
                    Day = new DateOnly(2026, 3, 22),
                    Description = new string('a', EntryDescription.MaxLength + 1),
                }
            )
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.1)]
    [InlineData(24.25)]
    public async Task Hours_are_positive_quarters_of_one_day(double hours) =>
        Assert.Equal(
            [TimeEntryRules.HoursMessage],
            await ErrorsAsync(Valid with { Hours = (decimal)hours })
        );

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(18, true)]
    [InlineData(19, false)]
    public async Task Only_on_days_on_the_team(int day, bool allowed)
    {
        var input = Valid with { Day = new DateOnly(2026, 3, day) };

        if (allowed)
            await LogAsync(input);
        else
            Assert.Equal([TimeEntryRules.NotOnTeamMessage], await ErrorsAsync(input));
    }

    [Theory]
    [InlineData(ProjectSnapshotStatus.Unknown, false)]
    [InlineData(ProjectSnapshotStatus.Planned, false)]
    [InlineData(ProjectSnapshotStatus.Active, true)]
    [InlineData(ProjectSnapshotStatus.OnHold, true)]
    [InlineData(ProjectSnapshotStatus.Closed, false)]
    [InlineData(ProjectSnapshotStatus.Cancelled, false)]
    public async Task Only_on_a_started_project_that_is_not_closed(
        ProjectSnapshotStatus status,
        bool allowed
    )
    {
        Knows(Shop with { Status = status });

        if (allowed)
            await LogAsync(Valid);
        else
            Assert.Equal([TimeEntryRules.ProjectStatusMessage], await ErrorsAsync(Valid));
    }

    [Fact]
    public async Task A_project_of_nobody_here_is_not_found() =>
        await Assert.ThrowsAsync<NotFoundException>(() =>
            LogAsync(Valid with { ProjectId = Guid.NewGuid() })
        );

    [Fact]
    public async Task A_day_has_24_hours_and_every_broken_rule_is_reported()
    {
        await LogAsync(Valid with { Hours = 20 });
        await LogAsync(Valid with { Hours = 4 });
        await LogAsync(Valid with { Hours = 24, Day = new DateOnly(2026, 3, 11) });

        Assert.Equal(
            [
                TimeEntryRules.WorkTypeNotYoursMessage(WorkType.Design),
                TimeEntryRules.DayTotalMessage(24.25m),
            ],
            await ErrorsAsync(Valid with { WorkType = WorkType.Design, Hours = 0.25m })
        );
    }

    [Fact]
    public async Task A_changed_entry_replaces_its_old_hours()
    {
        var entryId = await LogAsync(Valid with { Hours = 20 });

        var changed = await ChangeAsync(
            entryId,
            Valid with
            {
                Hours = 24,
                Description = "All day",
            }
        );

        Assert.Equal((entryId, 24m, "All day"), (changed.Id, changed.Hours, changed.Description));
        Assert.Equal(
            [TimeEntryRules.DayTotalMessage(24.25m)],
            await ErrorsAsync(Valid with { Hours = 0.25m })
        );
    }

    [Fact]
    public async Task A_changed_entry_stays_in_its_month()
    {
        Knows(Shop with { Members = [Shop.Members[0] with { From = new DateOnly(2026, 2, 1) }] });
        var entryId = await LogAsync(Valid);

        var thrown = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ChangeAsync(entryId, Valid with { Day = new DateOnly(2026, 2, 27) })
        );

        Assert.Equal(ChangeTimeEntryHandler.OtherMonthMessage, thrown.Message);
    }

    [Fact]
    public async Task A_removed_entry_no_longer_counts()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => ChangeAsync(Guid.NewGuid(), Valid));
        var entryId = await LogAsync(Valid with { Hours = 24 });

        Remove(entryId);

        await LogAsync(Valid with { Hours = 24 });
        Assert.Throws<NotFoundException>(() => Remove(entryId));
        await Assert.ThrowsAsync<NotFoundException>(() => ChangeAsync(entryId, Valid));
    }

    private void Knows(ProjectSnapshot project) =>
        _projects
            .GetProjectAsync(
                project.Id,
                OrganizationId.From(Organization),
                Arg.Any<CancellationToken>()
            )
            .Returns(project);

    private Task<(TimeEntryLogged, Wolverine.Marten.Events)> HandleAsync(LogTime command) =>
        LogTimeHandler.HandleAsync(command, _timesheet, _projects, Clock, CancellationToken.None);

    private async Task<Guid> LogAsync(TimeEntryInput input)
    {
        var (reply, stored) = await HandleAsync(new LogTime(Organization, Dev, input));
        _timesheet ??= Timesheet.Create(stored.OfType<TimesheetOpened>().Single());
        _timesheet.Apply(reply);
        return reply.Entry.Id;
    }

    private async Task<IReadOnlyCollection<string>> ErrorsAsync(TimeEntryInput input) =>
        (await Assert.ThrowsAsync<ValidationException>(() => LogAsync(input))).Errors;

    private async Task<TimeEntry> ChangeAsync(Guid entryId, TimeEntryInput input)
    {
        var (reply, stored) = await ChangeTimeEntryHandler.HandleAsync(
            new ChangeTimeEntry(Organization, Dev, new DateOnly(2026, 3, 1), entryId, input),
            _timesheet,
            _projects,
            Clock,
            CancellationToken.None
        );
        Assert.Same(reply, Assert.Single(stored));
        _timesheet!.Apply(reply);
        return reply.Entry;
    }

    private void Remove(Guid entryId)
    {
        var (reply, stored) = RemoveTimeEntryHandler.Handle(
            new RemoveTimeEntry(Organization, Dev, new DateOnly(2026, 3, 1), entryId),
            _timesheet,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _timesheet!.Apply(reply);
    }
}
