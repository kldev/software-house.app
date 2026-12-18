using SoftHouse.Delivery.Contracts;
using SoftHouse.Sales.Events;
using SoftHouse.Sales.Integration;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Sales.Domain.Tests.Opportunities;

public sealed class ProjectBudgetThresholdReachedHandlerTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 5, 4, 8, 0, 0, TimeSpan.Zero)
    );

    private static readonly UserRef Seller = new(Guid.NewGuid(), "Seller");

    private static readonly OpportunityOpened Opened = new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        "Online shop",
        new ClientRef(Guid.NewGuid(), "Acme"),
        Seller,
        ServiceKind.WebApplication,
        1_000m,
        Currency.EUR,
        null,
        Clock.UtcNow
    );

    private static readonly ProjectBudgetThresholdReached At80 = new(
        Opened.OpportunityId,
        Opened.OpportunityId,
        Opened.OrganizationId,
        "Online shop",
        80,
        220,
        260,
        Clock.UtcNow.AddDays(-5)
    );

    private readonly Opportunity _opportunity = Opportunity.Create(Opened);

    public ProjectBudgetThresholdReachedHandlerTests() =>
        _opportunity.Apply(
            new OpportunityClosedAsWon(
                Opened.OpportunityId,
                Opened.OrganizationId,
                1,
                Seller,
                Clock.UtcNow
            )
        );

    [Fact]
    public void A_call_is_planned_on_the_won_opportunity()
    {
        var planned = Assert.IsType<FollowUpScheduled>(Assert.Single(Handle(At80)));

        Assert.Equal(FollowUpKind.PhoneCall, planned.Kind);
        Assert.Equal(Clock.UtcNow + ProjectBudgetThresholdReachedHandler.TimeToCall, planned.DueAt);
        Assert.Null(planned.ScheduledBy);
        Assert.Equal(
            "Online shop: 84.6% of the sold hours are used (220 of 260). Talk about extending the contract.",
            planned.Note
        );
    }

    [Fact]
    public void A_repeated_message_plans_nothing_and_the_next_threshold_does()
    {
        _opportunity.Apply((FollowUpScheduled)Assert.Single(Handle(At80)));

        Assert.Empty(Handle(At80));
        Assert.Single(Handle(At80 with { ThresholdPercent = 100, UsedHours = 265 }));
    }

    [Fact]
    public void Another_organization_and_a_missing_opportunity_are_not_found()
    {
        Assert.Throws<NotFoundException>(() =>
            Handle(At80 with { OrganizationId = Guid.NewGuid() })
        );
        Assert.Throws<NotFoundException>(() =>
            ProjectBudgetThresholdReachedHandler.Handle(At80, null, Clock)
        );
    }

    private Wolverine.Marten.Events Handle(ProjectBudgetThresholdReached message) =>
        ProjectBudgetThresholdReachedHandler.Handle(message, _opportunity, Clock);
}
