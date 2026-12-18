using System.Globalization;
using NSubstitute;
using SoftHouse.Delivery.Application;
using SoftHouse.Delivery.Application.AddTeamMember;
using SoftHouse.Delivery.Application.RemoveTeamMember;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Delivery.Domain.Tests.Projects;

public sealed class TeamHandlersTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 2, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly Guid Id = Guid.NewGuid();
    private static readonly Guid Organization = Guid.NewGuid();
    private static readonly UserRef Manager = new(Guid.NewGuid(), "Manager");
    private static readonly UserRef Dev = new(Guid.NewGuid(), "Dev");
    private static readonly UserRef Tess = new(Guid.NewGuid(), "Tess");

    private static readonly AddTeamMember AddDev = new(
        Id,
        Organization,
        Dev.Id,
        [WorkType.Development],
        new DateOnly(2026, 3, 2),
        new DateOnly(2026, 3, 31),
        Manager
    );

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
            [
                new BudgetLine(WorkType.Development, 200, 180),
                new BudgetLine(WorkType.Testing, 60, 140),
            ],
            null,
            Currency.PLN,
            44_400m,
            null,
            Clock.UtcNow
        )
    );

    public TeamHandlersTests()
    {
        _project.Apply(
            new ProjectManagerAssigned(Id, Organization, Manager, Manager, Clock.UtcNow)
        );
        foreach (var user in new[] { Dev, Tess })
            _users
                .GetUserAsync(
                    user.Id,
                    OrganizationId.From(Organization),
                    Arg.Any<CancellationToken>()
                )
                .Returns(new UserSnapshot(user.Id, user.DisplayName, "someone@example.com", []));
    }

    [Fact]
    public async Task A_person_joins_for_a_time()
    {
        var added = await AddAsync(AddDev);

        Assert.Equal(
            new TeamMemberAdded(
                Id,
                Organization,
                Dev,
                added.WorkTypes,
                new DateOnly(2026, 3, 2),
                new DateOnly(2026, 3, 31),
                Manager,
                Clock.UtcNow
            ),
            added
        );
        Assert.Equal([WorkType.Development], added.WorkTypes);
    }

    [Fact]
    public async Task Every_invalid_field_is_reported_at_once()
    {
        var empty = await Assert.ThrowsAsync<ValidationException>(() =>
            AddAsync(AddDev with { UserId = null, WorkTypes = null, From = null })
        );
        Assert.Equal(
            [
                AddTeamMemberHandler.UserRequiredMessage,
                AddTeamMemberHandler.WorkTypesMessage,
                AddTeamMemberHandler.FromRequiredMessage,
            ],
            empty.Errors
        );
        Assert.Equal(["userId", "workTypes", "from"], empty.FieldErrors?.Keys);

        var wrong = await Assert.ThrowsAsync<ValidationException>(() =>
            AddAsync(
                AddDev with
                {
                    WorkTypes = [WorkType.Testing, WorkType.Testing],
                    To = new DateOnly(2026, 3, 1),
                }
            )
        );
        Assert.Equal(
            [AddTeamMemberHandler.WorkTypesMessage, AddTeamMemberHandler.ToMessage],
            wrong.Errors
        );
    }

    [Fact]
    public async Task Only_work_that_was_sold()
    {
        var thrown = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            AddAsync(
                AddDev with
                {
                    WorkTypes = [WorkType.Development, WorkType.Design, WorkType.Support],
                }
            )
        );

        Assert.Equal(
            AddTeamMemberHandler.NotInBudgetMessage([WorkType.Design, WorkType.Support]),
            thrown.Message
        );
    }

    [Theory]
    [InlineData("2026-03-31", null)]
    [InlineData("2026-02-01", "2026-03-02")]
    [InlineData("2026-03-10", "2026-03-11")]
    [InlineData("2026-02-01", null)]
    public async Task Periods_of_one_person_do_not_overlap(string from, string? to)
    {
        await AddAsync(AddDev);
        var again = AddDev with
        {
            From = DateOnly.Parse(from, CultureInfo.InvariantCulture),
            To = to is null ? null : DateOnly.Parse(to, CultureInfo.InvariantCulture),
        };

        var thrown = await Assert.ThrowsAsync<BusinessRuleException>(() => AddAsync(again));

        Assert.Equal(AddTeamMemberHandler.OverlapMessage, thrown.Message);
        await AddAsync(again with { UserId = Tess.Id });
    }

    [Fact]
    public async Task Removing_keeps_the_time_before_and_drops_the_time_after()
    {
        await AddAsync(AddDev);
        await AddAsync(AddDev with { From = new DateOnly(2026, 5, 1), To = null });
        await AddAsync(AddDev with { UserId = Tess.Id, To = null });

        Remove(Dev.Id, new DateOnly(2026, 3, 16));

        Assert.Equal(
            [(Dev, new DateOnly(2026, 3, 15)), (Tess, (DateOnly?)null)],
            _project.Team.Select(m => (m.Person, m.To))
        );
        // Back from the very day of the removal.
        await AddAsync(AddDev with { From = new DateOnly(2026, 3, 16) });
    }

    [Fact]
    public async Task Only_somebody_still_on_the_team_can_be_removed()
    {
        await AddAsync(AddDev);

        var after = Assert.Throws<BusinessRuleException>(() =>
            Remove(Dev.Id, new DateOnly(2026, 4, 1))
        );
        Assert.Throws<BusinessRuleException>(() => Remove(Tess.Id, new DateOnly(2026, 3, 2)));
        var missing = Assert.Throws<ValidationException>(() => Remove(Dev.Id, null));

        Assert.Equal(RemoveTeamMemberHandler.NotOnTeamMessage, after.Message);
        Assert.Equal([RemoveTeamMemberHandler.FromRequiredMessage], missing.Errors);
        Assert.Equal(["from"], missing.FieldErrors?.Keys);

        Remove(Dev.Id, new DateOnly(2026, 3, 2));
        Assert.Empty(_project.Team);
    }

    [Fact]
    public async Task Only_the_manager_and_not_after_the_closing()
    {
        await AddAsync(AddDev);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            AddAsync(AddDev with { UserId = Tess.Id, AddedBy = Tess })
        );
        Assert.Throws<ForbiddenException>(() => Remove(Dev.Id, new DateOnly(2026, 3, 3), Tess));

        _project.Apply(new ProjectClosed(Id, Organization, Manager, Clock.UtcNow));
        var add = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            AddAsync(AddDev with { UserId = Tess.Id })
        );
        var remove = Assert.Throws<BusinessRuleException>(() =>
            Remove(Dev.Id, new DateOnly(2026, 3, 3))
        );
        Assert.Equal(DeliveryAccess.ClosedMessage, add.Message);
        Assert.Equal(DeliveryAccess.ClosedMessage, remove.Message);
    }

    private async Task<TeamMemberAdded> AddAsync(AddTeamMember command)
    {
        var (reply, stored) = await AddTeamMemberHandler.HandleAsync(
            command,
            _project,
            _users,
            Clock,
            CancellationToken.None
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
        return reply;
    }

    private void Remove(Guid userId, DateOnly? from, UserRef? by = null)
    {
        var (reply, stored) = RemoveTeamMemberHandler.Handle(
            new RemoveTeamMember(Id, Organization, userId, from, by ?? Manager),
            _project,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _project.Apply(reply);
    }
}
