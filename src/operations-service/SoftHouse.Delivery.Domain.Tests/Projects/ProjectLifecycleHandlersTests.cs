using NSubstitute;
using SoftHouse.Delivery.Application;
using SoftHouse.Delivery.Application.AssignProjectManager;
using SoftHouse.Delivery.Application.CancelProject;
using SoftHouse.Delivery.Application.CloseProject;
using SoftHouse.Delivery.Application.HoldProject;
using SoftHouse.Delivery.Application.ResumeProject;
using SoftHouse.Delivery.Application.StartProject;
using SoftHouse.Delivery.Domain.ValueObjects;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Delivery.Domain.Tests.Projects;

public sealed class ProjectLifecycleHandlersTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 2, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly Guid Id = Guid.NewGuid();
    private static readonly Guid Organization = Guid.NewGuid();
    private static readonly UserRef Manager = new(Guid.NewGuid(), "Manager");
    private static readonly UserRef Other = new(Guid.NewGuid(), "Other");

    private readonly IUserSnapshotRepository _users = Substitute.For<IUserSnapshotRepository>();

    private readonly Project _project = Project.Create(
        new ProjectPlanned(
            Id,
            Organization,
            Id,
            "Online shop",
            new ClientRef(Guid.NewGuid(), "Acme"),
            new UserRef(Guid.NewGuid(), "Seller"),
            PricingModel.TimeAndMaterials,
            [new BudgetLine(WorkType.Development, 200, 180)],
            null,
            Currency.PLN,
            36_000m,
            null,
            Clock.UtcNow
        )
    );

    [Fact]
    public async Task Any_manager_assigns_and_takes_over()
    {
        Knows(Manager, Roles.ProjectManager);
        Knows(Other, Roles.ProjectManager);

        var assigned = await AssignAsync(Manager.Id, Other);
        Assert.Equal(
            new ProjectManagerAssigned(Id, Organization, Manager, Other, Clock.UtcNow),
            assigned
        );
        var again = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            AssignAsync(Manager.Id, Other)
        );
        Assert.Equal(AssignProjectManagerHandler.AlreadyAssignedMessage, again.Message);

        await AssignAsync(Other.Id, Other);
        Start(Other);
        Assert.Throws<ForbiddenException>(() => Hold(Manager));
    }

    [Fact]
    public async Task Only_a_known_project_manager_can_be_assigned()
    {
        Knows(Other, Roles.Developer);

        var missing = await Assert.ThrowsAsync<ValidationException>(() =>
            AssignAsync(null, Manager)
        );
        var developer = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            AssignAsync(Other.Id, Manager)
        );

        Assert.Equal([AssignProjectManagerHandler.RequiredMessage], missing.Errors);
        Assert.Equal(["managerId"], missing.FieldErrors?.Keys);
        Assert.Equal(AssignProjectManagerHandler.NotAManagerMessage, developer.Message);
        await Assert.ThrowsAsync<NotFoundException>(() => AssignAsync(Guid.NewGuid(), Manager));
    }

    [Fact]
    public async Task Every_status_allows_only_its_own_changes()
    {
        Managed();
        AssertRule(HoldProjectHandler.NotActiveMessage, () => Hold(Manager));
        AssertRule(ResumeProjectHandler.NotOnHoldMessage, () => Resume(Manager));
        AssertRule(CloseProjectHandler.NotStartedMessage, () => Close(Manager));

        Start(Manager);
        Assert.Equal(ProjectStatus.Active, _project.Status);
        AssertRule(StartProjectHandler.NotPlannedMessage, () => Start(Manager));
        AssertRule(ResumeProjectHandler.NotOnHoldMessage, () => Resume(Manager));

        Assert.Equal("Waiting", Hold(Manager, " Waiting ").Reason);
        Assert.Equal(ProjectStatus.OnHold, _project.Status);
        AssertRule(StartProjectHandler.NotPlannedMessage, () => Start(Manager));
        AssertRule(HoldProjectHandler.NotActiveMessage, () => Hold(Manager));

        Resume(Manager);
        Assert.Equal(ProjectStatus.Active, _project.Status);

        Close(Manager);
        Assert.Equal(ProjectStatus.Closed, _project.Status);
        AssertRule(DeliveryAccess.ClosedMessage, () => Start(Manager));
        AssertRule(DeliveryAccess.ClosedMessage, () => Hold(Manager));
        AssertRule(DeliveryAccess.ClosedMessage, () => Resume(Manager));
        AssertRule(DeliveryAccess.ClosedMessage, () => Close(Manager));
        var assign = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            AssignAsync(Other.Id, Other)
        );
        Assert.Equal(DeliveryAccess.ClosedMessage, assign.Message);
    }

    [Fact]
    public void A_project_on_hold_can_be_closed()
    {
        Managed();
        Start(Manager);
        Hold(Manager);

        Close(Manager);

        Assert.Equal(ProjectStatus.Closed, _project.Status);
    }

    [Fact]
    public async Task A_planned_project_is_cancelled_for_good()
    {
        Managed();

        Assert.Equal(
            new ProjectCancelled(Id, Organization, "No money", Manager, Clock.UtcNow),
            Cancel(Manager, " No money ")
        );

        Assert.Equal(ProjectStatus.Cancelled, _project.Status);
        AssertRule(DeliveryAccess.CancelledMessage, () => Start(Manager));
        AssertRule(DeliveryAccess.CancelledMessage, () => Close(Manager));
        AssertRule(DeliveryAccess.CancelledMessage, () => Cancel(Manager));
        var assign = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            AssignAsync(Other.Id, Other)
        );
        Assert.Equal(DeliveryAccess.CancelledMessage, assign.Message);
    }

    [Fact]
    public void A_started_project_is_closed_instead_of_cancelled()
    {
        Managed();
        Start(Manager);
        AssertRule(CancelProjectHandler.NotPlannedMessage, () => Cancel(Manager));

        Hold(Manager);
        AssertRule(CancelProjectHandler.NotPlannedMessage, () => Cancel(Manager));
    }

    [Fact]
    public void Only_the_manager_cancels_and_says_why()
    {
        Assert.Throws<ForbiddenException>(() => Cancel(Manager));
        Managed();

        Assert.Throws<ForbiddenException>(() => Cancel(Other));
        var empty = Assert.Throws<ValidationException>(() => Cancel(Manager, " "));
        Assert.Equal([StatusReason.RequiredMessage], empty.Errors);
        Assert.Equal(["reason"], empty.FieldErrors?.Keys);
        Assert.Equal(ProjectStatus.Planned, _project.Status);
    }

    [Fact]
    public void A_hold_needs_a_reason()
    {
        Managed();
        Start(Manager);

        var empty = Assert.Throws<ValidationException>(() => Hold(Manager, " "));
        var tooLong = Assert.Throws<ValidationException>(() =>
            Hold(Manager, new string('a', StatusReason.MaxLength + 1))
        );

        Assert.Equal([StatusReason.RequiredMessage], empty.Errors);
        Assert.Equal(["reason"], empty.FieldErrors?.Keys);
        Assert.Equal([StatusReason.TooLongMessage], tooLong.Errors);
    }

    [Fact]
    public void Nobody_else_changes_the_status()
    {
        Assert.Throws<ForbiddenException>(() => Start(Manager));
        Managed();

        Assert.Throws<ForbiddenException>(() => Start(Other));
        Assert.Throws<NotFoundException>(() =>
            StartProjectHandler.Handle(
                new StartProject(Id, Guid.NewGuid(), Manager),
                _project,
                Clock
            )
        );
        Assert.Throws<NotFoundException>(() =>
            StartProjectHandler.Handle(new StartProject(Id, Organization, Manager), null, Clock)
        );
    }

    private static void AssertRule(string message, Action change) =>
        Assert.Equal(message, Assert.Throws<BusinessRuleException>(change).Message);

    private void Knows(UserRef user, string role) =>
        _users
            .GetUserAsync(user.Id, OrganizationId.From(Organization), Arg.Any<CancellationToken>())
            .Returns(new UserSnapshot(user.Id, user.DisplayName, "someone@example.com", [role]));

    private void Managed() =>
        _project.Apply(
            new ProjectManagerAssigned(Id, Organization, Manager, Manager, Clock.UtcNow)
        );

    private async Task<ProjectManagerAssigned> AssignAsync(Guid? managerId, UserRef by)
    {
        var (reply, stored) = await AssignProjectManagerHandler.HandleAsync(
            new AssignProjectManager(Id, Organization, managerId, by),
            _project,
            _users,
            Clock,
            CancellationToken.None
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
        return reply;
    }

    private void Start(UserRef by)
    {
        var (reply, stored) = StartProjectHandler.Handle(
            new StartProject(Id, Organization, by),
            _project,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
    }

    private ProjectPutOnHold Hold(UserRef by, string reason = "Waiting")
    {
        var (reply, stored) = HoldProjectHandler.Handle(
            new HoldProject(Id, Organization, reason, by),
            _project,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
        return reply;
    }

    private ProjectCancelled Cancel(UserRef by, string reason = "The client gave up")
    {
        var (reply, stored) = CancelProjectHandler.Handle(
            new CancelProject(Id, Organization, reason, by),
            _project,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
        return reply;
    }

    private void Resume(UserRef by)
    {
        var (reply, stored) = ResumeProjectHandler.Handle(
            new ResumeProject(Id, Organization, by),
            _project,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
    }

    private void Close(UserRef by)
    {
        var (reply, stored) = CloseProjectHandler.Handle(
            new CloseProject(Id, Organization, by),
            _project,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
    }
}
