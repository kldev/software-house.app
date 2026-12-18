using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.ChangeOpportunityStage;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Sales.Domain.Tests.Opportunities;

public sealed class ChangeOpportunityStageHandlerTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 2, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly UserRef Owner = new(Guid.NewGuid(), "Test Seller");
    private static readonly UserRef Other = new(Guid.NewGuid(), "Other Seller");

    private static readonly OpportunityOpened Opened = new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        "Online shop",
        new ClientRef(Guid.NewGuid(), "Acme"),
        Owner,
        ServiceKind.Consulting,
        1_000m,
        Currency.EUR,
        null,
        Clock.UtcNow
    );

    private static readonly ChangeOpportunityStage ToQualified = new(
        Opened.OpportunityId,
        Opened.OrganizationId,
        OpportunityStage.Lead,
        OpportunityStage.Qualified,
        new SalesActor(Owner, IsManager: false)
    );

    private readonly Opportunity _opportunity = Opportunity.Create(Opened);

    [Fact]
    public void Its_salesperson_moves_it_and_the_reply_is_the_stored_event()
    {
        var (reply, stored) = Handle(ToQualified);

        Assert.Equal(
            new OpportunityStageChanged(
                Opened.OpportunityId,
                Opened.OrganizationId,
                OpportunityStage.Lead,
                OpportunityStage.Qualified,
                Owner,
                Clock.UtcNow
            ),
            reply
        );
        Assert.Same(reply, Assert.Single(stored));
    }

    [Fact]
    public void It_can_skip_stages_and_go_back()
    {
        Move(OpportunityStage.Lead, OpportunityStage.Negotiation);
        Move(OpportunityStage.Negotiation, OpportunityStage.Proposal);

        Assert.Equal(OpportunityStage.Proposal, _opportunity.Stage);
    }

    [Fact]
    public void A_manager_moves_anybodys()
    {
        var (reply, _) = Handle(ToQualified with { Actor = new SalesActor(Other, true) });

        Assert.Equal(Other, reply.ChangedBy);
    }

    [Fact]
    public void Another_salesperson_is_forbidden()
    {
        var thrown = Assert.Throws<ForbiddenException>(() =>
            Handle(ToQualified with { Actor = new SalesActor(Other, false) })
        );

        Assert.Equal(SalesAccess.NotYoursMessage, thrown.Message);
    }

    [Fact]
    public void Missing_and_another_organizations_are_the_same_not_found()
    {
        var missing = Assert.Throws<NotFoundException>(() =>
            ChangeOpportunityStageHandler.Handle(ToQualified, null, Clock)
        );
        // Even a manager: the organization is checked before the role.
        var foreign = Assert.Throws<NotFoundException>(() =>
            Handle(
                ToQualified with
                {
                    OrganizationId = Guid.NewGuid(),
                    Actor = new SalesActor(Other, true),
                }
            )
        );

        Assert.Equal(missing.Message, foreign.Message);
    }

    [Fact]
    public void A_stage_that_is_no_longer_true_is_a_conflict()
    {
        Move(OpportunityStage.Lead, OpportunityStage.Proposal);

        var thrown = Assert.Throws<ConflictException>(() => Handle(ToQualified));

        Assert.Equal(
            ChangeOpportunityStageHandler.MovedMessage(OpportunityStage.Proposal),
            thrown.Message
        );
    }

    [Theory]
    [InlineData(OpportunityStage.Won)]
    [InlineData(OpportunityStage.Lost)]
    public void Closing_is_not_a_stage_change(OpportunityStage closed)
    {
        var thrown = Assert.Throws<ValidationException>(() =>
            Handle(ToQualified with { To = closed })
        );

        Assert.Equal([ChangeOpportunityStageHandler.ToMessage], thrown.Errors);
    }

    [Fact]
    public void Missing_and_unknown_stages_are_reported_at_once()
    {
        var thrown = Assert.Throws<ValidationException>(() =>
            Handle(ToQualified with { From = null, To = (OpportunityStage)99 })
        );

        Assert.Equal(
            [ChangeOpportunityStageHandler.FromMessage, ChangeOpportunityStageHandler.ToMessage],
            thrown.Errors
        );
    }

    [Fact]
    public void Moving_to_the_same_stage_is_refused()
    {
        var thrown = Assert.Throws<ValidationException>(() =>
            Handle(ToQualified with { To = OpportunityStage.Lead })
        );

        Assert.Equal([ChangeOpportunityStageHandler.SameStageMessage], thrown.Errors);
    }

    private void Move(OpportunityStage from, OpportunityStage to) =>
        _opportunity.Apply(Handle(ToQualified with { From = from, To = to }).Reply);

    private (OpportunityStageChanged Reply, Wolverine.Marten.Events Stored) Handle(
        ChangeOpportunityStage command
    ) => ChangeOpportunityStageHandler.Handle(command, _opportunity, Clock);
}
