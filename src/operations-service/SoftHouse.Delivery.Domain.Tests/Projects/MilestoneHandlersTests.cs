using SoftHouse.Delivery.Application;
using SoftHouse.Delivery.Application.AddMilestone;
using SoftHouse.Delivery.Application.ReachMilestone;
using SoftHouse.Delivery.Application.RemoveMilestone;
using SoftHouse.Delivery.Domain.ValueObjects;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Delivery.Domain.Tests.Projects;

public sealed class MilestoneHandlersTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 2, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly DateOnly April = new(2026, 4, 1);
    private static readonly Guid Id = Guid.NewGuid();
    private static readonly Guid Organization = Guid.NewGuid();
    private static readonly UserRef Manager = new(Guid.NewGuid(), "Manager");
    private static readonly UserRef Other = new(Guid.NewGuid(), "Other");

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

    public MilestoneHandlersTests() =>
        _project.Apply(
            new ProjectManagerAssigned(Id, Organization, Manager, Manager, Clock.UtcNow)
        );

    [Fact]
    public void They_stand_in_the_order_of_their_days()
    {
        Add("Launch", April.AddDays(30));
        var first = Add(" First version ", April);

        Assert.Equal(
            new MilestoneAdded(
                Id,
                Organization,
                first.MilestoneId,
                "First version",
                April,
                Manager,
                Clock.UtcNow
            ),
            first
        );
        Assert.Equal(["First version", "Launch"], _project.Milestones.Select(m => m.Name));
    }

    [Fact]
    public void A_name_and_a_day_are_required_and_said_at_once()
    {
        var empty = Assert.Throws<ValidationException>(() => Add(" ", null));
        var tooLong = Assert.Throws<ValidationException>(() =>
            Add(new string('a', MilestoneName.MaxLength + 1), April)
        );

        Assert.Equal(
            [MilestoneName.RequiredMessage, AddMilestoneHandler.DueRequiredMessage],
            empty.Errors
        );
        Assert.Equal(["name", "dueOn"], empty.FieldErrors?.Keys);
        Assert.Equal([MilestoneName.TooLongMessage], tooLong.Errors);
    }

    [Fact]
    public void Reached_once_after_the_start_and_then_it_stays()
    {
        var id = Add("First version", April).MilestoneId;
        var other = Add("Launch", April).MilestoneId;
        AssertRule(ReachMilestoneHandler.NotStartedMessage, () => Reach(id));
        Start();

        Reach(id);

        Assert.Equal(
            [(id, (DateTimeOffset?)Clock.UtcNow), (other, null)],
            _project.Milestones.Select(m => (m.Id, m.ReachedAt))
        );
        AssertRule(DeliveryAccess.ReachedMessage, () => Reach(id));
        AssertRule(DeliveryAccess.ReachedMessage, () => Remove(id));
    }

    [Fact]
    public void One_that_is_not_reached_can_be_removed()
    {
        var id = Add("First version", April).MilestoneId;

        Remove(id);

        Assert.Empty(_project.Milestones);
        Assert.Throws<NotFoundException>(() => Remove(id));
    }

    [Fact]
    public void Only_the_manager_and_only_until_the_project_ends()
    {
        var id = Add("First version", April).MilestoneId;
        Assert.Throws<ForbiddenException>(() => Add("Launch", April, Other));
        Assert.Throws<ForbiddenException>(() => Reach(id, Other));
        Assert.Throws<ForbiddenException>(() => Remove(id, Other));

        Start();
        _project.Apply(new ProjectClosed(Id, Organization, Manager, Clock.UtcNow));

        AssertRule(DeliveryAccess.ClosedMessage, () => Add("Launch", April));
        AssertRule(DeliveryAccess.ClosedMessage, () => Reach(id));
        AssertRule(DeliveryAccess.ClosedMessage, () => Remove(id));
    }

    private static void AssertRule(string message, Action change) =>
        Assert.Equal(message, Assert.Throws<BusinessRuleException>(change).Message);

    private void Start() =>
        _project.Apply(new ProjectStarted(Id, Organization, Manager, Clock.UtcNow));

    private MilestoneAdded Add(string? name, DateOnly? dueOn, UserRef? by = null)
    {
        var (reply, stored) = AddMilestoneHandler.Handle(
            new AddMilestone(Id, Organization, name, dueOn, by ?? Manager),
            _project,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
        return reply;
    }

    private void Reach(Guid id, UserRef? by = null)
    {
        var (reply, stored) = ReachMilestoneHandler.Handle(
            new ReachMilestone(Id, Organization, id, by ?? Manager),
            _project,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
    }

    private void Remove(Guid id, UserRef? by = null)
    {
        var (reply, stored) = RemoveMilestoneHandler.Handle(
            new RemoveMilestone(Id, Organization, id, by ?? Manager),
            _project,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
    }
}
