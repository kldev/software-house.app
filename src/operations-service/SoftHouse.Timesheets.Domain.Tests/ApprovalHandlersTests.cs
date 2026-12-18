using NSubstitute;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using SoftHouse.Timesheets.Application;
using SoftHouse.Timesheets.Application.ApproveProjectHours;
using SoftHouse.Timesheets.Application.ChangeTimeEntry;
using SoftHouse.Timesheets.Application.CorrectTimesheet;
using SoftHouse.Timesheets.Application.LogTime;
using SoftHouse.Timesheets.Application.RejectTimesheet;
using SoftHouse.Timesheets.Application.RemoveTimeEntry;
using SoftHouse.Timesheets.Application.SubmitTimesheet;
using SoftHouse.Timesheets.Contracts;
using SoftHouse.Timesheets.Domain.ValueObjects;
using SoftHouse.Timesheets.Events;

namespace SoftHouse.Timesheets.Domain.Tests;

public sealed class ApprovalHandlersTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero)
    );

    private static readonly DateOnly March = new(2026, 3, 1);
    private static readonly Guid Organization = Guid.NewGuid();
    private static readonly UserRef Dev = new(Guid.NewGuid(), "Dev");
    private static readonly UserRef Pat = new(Guid.NewGuid(), "Pat");
    private static readonly UserRef Ola = new(Guid.NewGuid(), "Ola");
    private static readonly ProjectRef Shop = new(Guid.NewGuid(), "Online shop", "Acme");
    private static readonly ProjectRef Portal = new(Guid.NewGuid(), "Portal", "Globex");

    private readonly IProjectSnapshotRepository _projects =
        Substitute.For<IProjectSnapshotRepository>();

    private readonly List<object> _sent = [];

    private readonly Timesheet _timesheet = Timesheet.Create(
        new TimesheetOpened(
            TimesheetId.For(Organization, Dev.Id, March),
            Organization,
            Dev,
            March,
            Clock.UtcNow
        )
    );

    public ApprovalHandlersTests()
    {
        RunBy(Shop, Pat);
        RunBy(Portal, Ola);
    }

    [Fact]
    public void Sending_sums_the_hours_of_each_project()
    {
        Book(Shop, 8);
        Book(Portal, 2.5m);
        Book(Shop with { Name = "Web shop" }, 4);

        var submitted = Submit();

        Assert.Equal(
            (_timesheet.Id, Dev, 1),
            (submitted.TimesheetId, submitted.Person, submitted.Submission)
        );
        Assert.Equal(
            [new ProjectHours(Shop with { Name = "Web shop" }, 12), new ProjectHours(Portal, 2.5m)],
            submitted.Projects
        );
        Assert.Equal(TimesheetStatus.Submitted, _timesheet.Status);
    }

    [Fact]
    public void A_month_without_hours_is_not_sent()
    {
        var command = new SubmitTimesheet(Organization, Dev, March);

        foreach (var timesheet in new[] { null, _timesheet })
        {
            var thrown = Assert.Throws<BusinessRuleException>(() =>
                SubmitTimesheetHandler.Handle(command, timesheet, Clock)
            );
            Assert.Equal(SubmitTimesheetHandler.EmptyMessage, thrown.Message);
        }
    }

    [Fact]
    public async Task The_last_approval_completes_the_month()
    {
        Book(Shop, 8);
        Book(Portal, 4);
        Submit();

        var first = await ApproveAsync(Shop, Pat);
        Assert.Equal(TimesheetStatus.Submitted, _timesheet.Status);
        var last = await ApproveAsync(Portal, Ola);

        Assert.Equal(
            [
                new ProjectHoursApproved(
                    _timesheet.Id,
                    Organization,
                    Dev,
                    1,
                    Shop,
                    Pat,
                    Clock.UtcNow
                ),
            ],
            first
        );
        Assert.Equal(
            [
                new ProjectHoursApproved(
                    _timesheet.Id,
                    Organization,
                    Dev,
                    1,
                    Portal,
                    Ola,
                    Clock.UtcNow
                ),
                new TimesheetFullyApproved(_timesheet.Id, Organization, Dev, 1, Clock.UtcNow),
            ],
            last
        );
        Assert.Equal(TimesheetStatus.Approved, _timesheet.Status);
    }

    [Fact]
    public async Task Only_a_complete_month_leaves_the_module_with_its_sums()
    {
        Book(Shop, 8);
        Book(Shop, 1.5m);
        Book(Shop, 2, WorkType.Testing);
        Book(Portal, 4);
        Submit();

        await ApproveAsync(Shop, Pat);
        Assert.Empty(_sent);
        await ApproveAsync(Portal, Ola);

        var message = Assert.IsType<TimesheetApproved>(Assert.Single(_sent));
        Assert.Equal(
            (_timesheet.Id, Organization, Dev, March, Clock.UtcNow),
            (
                message.TimesheetId,
                message.OrganizationId,
                message.Person,
                message.Month,
                message.OccurredAt
            )
        );
        Assert.Equal(
            [
                new ApprovedHours(Shop.Id, WorkType.Development, 9.5m),
                new ApprovedHours(Shop.Id, WorkType.Testing, 2),
                new ApprovedHours(Portal.Id, WorkType.Development, 4),
            ],
            message.Lines
        );
    }

    [Fact]
    public async Task A_manager_decides_only_about_their_own_project()
    {
        Book(Shop, 8);
        Submit();

        await Assert.ThrowsAsync<ForbiddenException>(() => ApproveAsync(Shop, Ola));
        await Assert.ThrowsAsync<ForbiddenException>(() => RejectAsync(Shop, Ola, "No"));
        // Her project, but this month has no hours on it.
        await NotWaitingAsync(() => ApproveAsync(Portal, Ola));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            ApproveAsync(new ProjectRef(Guid.NewGuid(), "Unknown", "Nobody"), Pat)
        );
    }

    [Fact]
    public async Task Another_organization_finds_nothing()
    {
        Book(Shop, 8);
        Submit();
        var decision = new Decision(_timesheet.Id, Shop.Id, Guid.NewGuid(), 1, Pat);

        foreach (var timesheet in new[] { null, _timesheet })
            await Assert.ThrowsAsync<NotFoundException>(() =>
                ApproveProjectHoursHandler.HandleAsync(
                    new ApproveProjectHours(decision),
                    timesheet,
                    _projects,
                    Clock,
                    CancellationToken.None
                )
            );
    }

    [Fact]
    public async Task Only_what_waits_can_be_decided()
    {
        Book(Shop, 8);
        Book(Portal, 8);
        await NotWaitingAsync(() => ApproveAsync(Shop, Pat));
        Submit();
        await ApproveAsync(Shop, Pat);

        await NotWaitingAsync(() => ApproveAsync(Shop, Pat));
        await NotWaitingAsync(() => RejectAsync(Shop, Pat, "Too late"));
    }

    [Fact]
    public async Task After_a_rejection_every_project_is_approved_again()
    {
        Book(Shop, 8);
        Book(Portal, 8);
        Submit();
        await ApproveAsync(Shop, Pat);

        var rejected = await RejectAsync(Portal, Ola, " It was 4 hours ");

        Assert.Equal(
            new TimesheetRejected(
                _timesheet.Id,
                Organization,
                Dev,
                1,
                Portal,
                "It was 4 hours",
                Ola,
                Clock.UtcNow
            ),
            rejected
        );
        Assert.True(_timesheet.CanBeChanged);
        Assert.Equal((2, 2), (Submit().Submission, _timesheet.WaitingCount));
        // Pat still looks at the hours from before the correction.
        await Assert.ThrowsAsync<ConflictException>(() => ApproveAsync(Shop, Pat, submission: 1));
        await ApproveAsync(Shop, Pat, submission: 2);
    }

    [Fact]
    public async Task A_rejection_says_why()
    {
        Book(Shop, 8);
        Submit();

        var missing = await Assert.ThrowsAsync<ValidationException>(() =>
            RejectAsync(Shop, Pat, " ")
        );
        var tooLong = await Assert.ThrowsAsync<ValidationException>(() =>
            RejectAsync(Shop, Pat, new string('a', RejectionReason.MaxLength + 1))
        );

        Assert.Equal([RejectionReason.RequiredMessage], missing.Errors);
        Assert.Equal(["reason"], missing.FieldErrors?.Keys);
        Assert.Equal([RejectionReason.TooLongMessage], tooLong.Errors);
    }

    [Fact]
    public async Task Nothing_changes_after_sending_or_approval()
    {
        var entryId = Book(Shop, 8);
        Submit();
        await CheckAsync();
        await ApproveAsync(Shop, Pat);
        await CheckAsync();
        return;

        async Task CheckAsync()
        {
            var input = new TimeEntryInput(Shop.Id, March, WorkType.Development, 1, "More");
            var messages = new[]
            {
                await Assert.ThrowsAsync<BusinessRuleException>(() =>
                    LogTimeHandler.HandleAsync(
                        new LogTime(Organization, Dev, input),
                        _timesheet,
                        _projects,
                        Clock,
                        CancellationToken.None
                    )
                ),
                await Assert.ThrowsAsync<BusinessRuleException>(() =>
                    ChangeTimeEntryHandler.HandleAsync(
                        new ChangeTimeEntry(Organization, Dev, March, entryId, input),
                        _timesheet,
                        _projects,
                        Clock,
                        CancellationToken.None
                    )
                ),
                Assert.Throws<BusinessRuleException>(() =>
                    RemoveTimeEntryHandler.Handle(
                        new RemoveTimeEntry(Organization, Dev, March, entryId),
                        _timesheet,
                        Clock
                    )
                ),
            }.Select(thrown => thrown.Message);
            Assert.All(messages, m => Assert.Equal(TimeEntryRules.NotEditableMessage, m));
            var again = Assert.Throws<BusinessRuleException>(Submit);
            Assert.Equal(SubmitTimesheetHandler.AlreadySentMessage, again.Message);
        }
    }

    [Fact]
    public async Task Only_an_approved_month_is_corrected_and_with_a_reason()
    {
        NotApproved(null);
        Book(Shop, 8);
        NotApproved(_timesheet);
        Submit();
        NotApproved(_timesheet);
        await ApproveAsync(Shop, Pat);

        var missing = Assert.Throws<ValidationException>(() => Correct(" "));
        var tooLong = Assert.Throws<ValidationException>(() =>
            Correct(new string('a', CorrectionReason.MaxLength + 1))
        );
        Assert.Equal([CorrectionReason.RequiredMessage], missing.Errors);
        Assert.Equal(["reason"], missing.FieldErrors?.Keys);
        Assert.Equal([CorrectionReason.TooLongMessage], tooLong.Errors);

        Assert.Equal(
            new TimesheetCorrectionStarted(
                _timesheet.Id,
                Organization,
                Dev,
                "Wrong project",
                Clock.UtcNow
            ),
            Correct(" Wrong project ")
        );
        Assert.True(_timesheet.CanBeChanged);
        NotApproved(_timesheet);
        return;

        static void NotApproved(Timesheet? timesheet) =>
            Assert.Equal(
                CorrectTimesheetHandler.NotApprovedMessage,
                Assert
                    .Throws<BusinessRuleException>(() =>
                        CorrectTimesheetHandler.Handle(
                            new CorrectTimesheet(Organization, Dev, March, "Why"),
                            timesheet,
                            Clock
                        )
                    )
                    .Message
            );
    }

    [Fact]
    public async Task A_correction_sends_only_the_difference()
    {
        Book(Shop, 8);
        var mistake = Book(Portal, 4);
        Submit();
        await ApproveAsync(Shop, Pat);
        await ApproveAsync(Portal, Ola);
        Correct("Not on the portal");
        Remove(mistake);
        Book(Shop, 1.5m);
        Book(Shop, 2, WorkType.Testing);

        // Ola approves that her project has lost its hours.
        Assert.Equal(
            [new ProjectHours(Shop, 11.5m), new ProjectHours(Portal, 0)],
            Submit().Projects
        );
        await ApproveAsync(Shop, Pat, 2);
        Assert.Single(_sent);
        await ApproveAsync(Portal, Ola, 2);

        var message = Assert.IsType<TimesheetApproved>(_sent[^1]);
        Assert.Equal((2, 2), (_sent.Count, message.Submission));
        Assert.Equal(
            [
                new ApprovedHours(Shop.Id, WorkType.Development, 1.5m),
                new ApprovedHours(Shop.Id, WorkType.Testing, 2),
                new ApprovedHours(Portal.Id, WorkType.Development, -4),
            ],
            message.Lines
        );
    }

    [Fact]
    public async Task The_next_correction_starts_from_the_last_one()
    {
        Book(Shop, 8);
        var mistake = Book(Portal, 4);
        Submit();
        await ApproveAsync(Shop, Pat);
        await ApproveAsync(Portal, Ola);
        Correct("Not on the portal");
        Remove(mistake);
        Submit();
        await ApproveAsync(Shop, Pat, 2);
        await ApproveAsync(Portal, Ola, 2);

        Correct("Nothing after all");
        Assert.Equal([new ProjectHours(Shop, 8)], Submit().Projects);
        await ApproveAsync(Shop, Pat, 3);

        Assert.Equal(TimesheetStatus.Approved, _timesheet.Status);
        Assert.Equal(2, _sent.Count);
    }

    [Fact]
    public async Task A_rejected_correction_is_still_compared_with_what_was_approved()
    {
        Book(Shop, 8);
        Submit();
        await ApproveAsync(Shop, Pat);
        Correct("Two hours more");
        var tooMuch = Book(Shop, 4);
        Submit();
        await RejectAsync(Shop, Pat, "It was two", 2);
        Remove(tooMuch);
        Book(Shop, 2);
        Submit();
        await ApproveAsync(Shop, Pat, 3);

        Assert.Equal(
            [new ApprovedHours(Shop.Id, WorkType.Development, 2)],
            Assert.IsType<TimesheetApproved>(_sent[^1]).Lines
        );
    }

    private static async Task NotWaitingAsync(Func<Task> decide) =>
        Assert.Equal(
            ApprovalRules.NotWaitingMessage,
            (await Assert.ThrowsAsync<BusinessRuleException>(decide)).Message
        );

    private void RunBy(ProjectRef project, UserRef manager) =>
        _projects
            .GetProjectAsync(
                project.Id,
                OrganizationId.From(Organization),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ProjectSnapshot(
                    project.Id,
                    project.Name,
                    project.ClientName,
                    PricingModel.TimeAndMaterials,
                    ProjectSnapshotStatus.Active
                )
                {
                    ManagerId = manager.Id,
                }
            );

    private Guid Book(ProjectRef project, decimal hours, WorkType workType = WorkType.Development)
    {
        var entry = new TimeEntry(Guid.NewGuid(), March, project, workType, hours, "Work");
        _timesheet.Apply(
            new TimeEntryLogged(_timesheet.Id, Organization, Dev, entry, Clock.UtcNow)
        );
        return entry.Id;
    }

    private void Remove(Guid entryId) =>
        _timesheet.Apply(
            new TimeEntryRemoved(_timesheet.Id, Organization, Dev, entryId, Clock.UtcNow)
        );

    private TimesheetCorrectionStarted Correct(string reason)
    {
        var (reply, stored) = CorrectTimesheetHandler.Handle(
            new CorrectTimesheet(Organization, Dev, March, reason),
            _timesheet,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _timesheet.Apply(reply);
        return reply;
    }

    private TimesheetSubmitted Submit()
    {
        var (reply, stored) = SubmitTimesheetHandler.Handle(
            new SubmitTimesheet(Organization, Dev, March),
            _timesheet,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _timesheet.Apply(reply);
        return reply;
    }

    private async Task<Wolverine.Marten.Events> ApproveAsync(
        ProjectRef project,
        UserRef manager,
        int submission = 1
    )
    {
        var (reply, stored, outgoing) = await ApproveProjectHoursHandler.HandleAsync(
            new ApproveProjectHours(
                new Decision(_timesheet.Id, project.Id, Organization, submission, manager)
            ),
            _timesheet,
            _projects,
            Clock,
            CancellationToken.None
        );
        _timesheet.Apply(reply);
        foreach (var completed in stored.OfType<TimesheetFullyApproved>())
            _timesheet.Apply(completed);
        _sent.AddRange(outgoing);
        return stored;
    }

    private async Task<TimesheetRejected> RejectAsync(
        ProjectRef project,
        UserRef manager,
        string reason,
        int submission = 1
    )
    {
        var (reply, stored) = await RejectTimesheetHandler.HandleAsync(
            new RejectTimesheet(
                new Decision(_timesheet.Id, project.Id, Organization, submission, manager),
                reason
            ),
            _timesheet,
            _projects,
            Clock,
            CancellationToken.None
        );
        Assert.Same(reply, Assert.Single(stored));
        _timesheet.Apply(reply);
        return reply;
    }
}
