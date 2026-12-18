using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.CompleteFollowUp;
using SoftHouse.Sales.Application.ScheduleFollowUp;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Sales.Domain.Tests.Opportunities;

public sealed class FollowUpHandlersTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 2, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly SalesActor Owner = new(new UserRef(Guid.NewGuid(), "Seller"), false);
    private static readonly SalesActor Other = new(new UserRef(Guid.NewGuid(), "Other"), false);
    private static readonly SalesActor Manager = new(new UserRef(Guid.NewGuid(), "Boss"), true);

    private static readonly OpportunityOpened Opened = new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        "Online shop",
        new ClientRef(Guid.NewGuid(), "Acme"),
        Owner.User,
        ServiceKind.WebApplication,
        1_000m,
        Currency.EUR,
        null,
        Clock.UtcNow
    );

    private static readonly ScheduleFollowUp Call = new(
        Opened.OpportunityId,
        Opened.OrganizationId,
        FollowUpKind.PhoneCall,
        new DateTimeOffset(2026, 3, 5, 12, 0, 0, TimeSpan.FromHours(1)),
        " Ask about the budget ",
        Owner
    );

    private readonly Opportunity _opportunity = Opportunity.Create(Opened);

    [Fact]
    public void Planned_with_its_due_time_in_utc()
    {
        var scheduled = Schedule(Call);

        Assert.Equal(
            new FollowUpScheduled(
                Opened.OpportunityId,
                Opened.OrganizationId,
                scheduled.FollowUpId,
                FollowUpKind.PhoneCall,
                new DateTimeOffset(2026, 3, 5, 11, 0, 0, TimeSpan.Zero),
                "Ask about the budget",
                Owner.User,
                Clock.UtcNow
            ),
            scheduled
        );
        Assert.Equal(TimeSpan.Zero, scheduled.DueAt.Offset);
    }

    [Fact]
    public void Every_invalid_field_is_reported_at_once()
    {
        var thrown = Assert.Throws<ValidationException>(() =>
            Schedule(
                Call with
                {
                    Kind = null,
                    DueAt = Clock.UtcNow,
                    Note = new string('a', FollowUpNote.MaxLength + 1),
                }
            )
        );

        Assert.Equal(
            [
                ScheduleFollowUpHandler.KindMessage,
                ScheduleFollowUpHandler.DueAtMessage,
                FollowUpNote.TooLongMessage,
            ],
            thrown.Errors
        );
    }

    [Fact]
    public void The_due_time_and_the_note_are_required()
    {
        var thrown = Assert.Throws<ValidationException>(() =>
            Schedule(Call with { DueAt = null, Note = " " })
        );

        Assert.Equal(
            [ScheduleFollowUpHandler.DueAtMessage, FollowUpNote.RequiredMessage],
            thrown.Errors
        );
    }

    [Fact]
    public void Each_is_completed_once_on_its_own()
    {
        var first = Schedule(Call).FollowUpId;
        var second = Schedule(Call with { Kind = FollowUpKind.Email }).FollowUpId;

        var completed = Complete(first, Manager);

        Assert.Equal(
            new FollowUpCompleted(
                Opened.OpportunityId,
                Opened.OrganizationId,
                first,
                Manager.User,
                Clock.UtcNow
            ),
            completed
        );
        Assert.Equal(
            CompleteFollowUpHandler.AlreadyCompletedMessage,
            Assert.Throws<BusinessRuleException>(() => Complete(first, Owner)).Message
        );
        Complete(second, Owner);
    }

    [Fact]
    public void One_that_does_not_exist_is_not_found() =>
        Assert.Throws<NotFoundException>(() => Complete(Guid.NewGuid(), Owner));

    [Fact]
    public void After_the_closing_none_can_be_planned_but_a_planned_one_can_be_completed()
    {
        var planned = Schedule(Call).FollowUpId;
        _opportunity.Apply(
            new OpportunityClosedAsWon(
                Opened.OpportunityId,
                Opened.OrganizationId,
                1,
                Owner.User,
                Clock.UtcNow
            )
        );

        var refused = Assert.Throws<BusinessRuleException>(() => Schedule(Call));

        Assert.Equal(SalesAccess.ClosedMessage, refused.Message);
        Complete(planned, Owner);
    }

    [Fact]
    public void Another_salesperson_and_another_organization_are_refused()
    {
        var planned = Schedule(Call).FollowUpId;

        Assert.Throws<ForbiddenException>(() => Schedule(Call with { Actor = Other }));
        Assert.Throws<ForbiddenException>(() => Complete(planned, Other));
        Assert.Throws<NotFoundException>(() =>
            Schedule(Call with { OrganizationId = Guid.NewGuid(), Actor = Manager })
        );
        Assert.Throws<NotFoundException>(() => Complete(planned, Manager, Guid.NewGuid()));
    }

    private FollowUpScheduled Schedule(ScheduleFollowUp command)
    {
        var (reply, stored) = ScheduleFollowUpHandler.Handle(command, _opportunity, Clock);
        Assert.Same(reply, Assert.Single(stored));
        _opportunity.Apply(reply);
        return reply;
    }

    private FollowUpCompleted Complete(
        Guid followUpId,
        SalesActor actor,
        Guid? organizationId = null
    )
    {
        var (reply, stored) = CompleteFollowUpHandler.Handle(
            new CompleteFollowUp(
                Opened.OpportunityId,
                organizationId ?? Opened.OrganizationId,
                followUpId,
                actor
            ),
            _opportunity,
            Clock
        );
        Assert.Same(reply, Assert.Single(stored));
        _opportunity.Apply(reply);
        return reply;
    }
}
