using NSubstitute;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.AcceptOffer;
using SoftHouse.Sales.Application.ChangeOpportunityStage;
using SoftHouse.Sales.Application.DraftOffer;
using SoftHouse.Sales.Application.LoseOpportunity;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Application.WinOpportunity;
using SoftHouse.Sales.Contracts;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Sales.Domain.Tests.Opportunities;

/// <summary>Winning and losing an opportunity, and what is no longer possible afterwards.</summary>
public sealed class ClosingHandlersTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 2, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly SalesActor Owner = new(new UserRef(Guid.NewGuid(), "Seller"), false);
    private static readonly SalesActor Other = new(new UserRef(Guid.NewGuid(), "Other"), false);
    private static readonly SalesActor Manager = new(new UserRef(Guid.NewGuid(), "Boss"), true);

    /// <summary>Registered under another name since the opportunity was opened.</summary>
    private static readonly ClientSnapshot ClientNow = new(Guid.NewGuid(), "Acme Group", "12345");

    private static readonly OpportunityOpened Opened = new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        "Online shop",
        new ClientRef(ClientNow.Id, "Acme"),
        Owner.User,
        ServiceKind.WebApplication,
        1_000m,
        Currency.EUR,
        new DateOnly(2026, 4, 1),
        Clock.UtcNow
    );

    private static readonly OfferDrafted Offer = new(
        Opened.OpportunityId,
        Opened.OrganizationId,
        1,
        PricingModel.TimeAndMaterials,
        [new OfferLine(WorkType.Development, 200, 180), new OfferLine(WorkType.Testing, 60, 140)],
        null,
        Currency.PLN,
        44_400m,
        Owner.User,
        Clock.UtcNow
    );

    private static readonly WinOpportunity Win = new(
        Opened.OpportunityId,
        Opened.OrganizationId,
        Owner
    );

    private static readonly LoseOpportunity Lose = new(
        Opened.OpportunityId,
        Opened.OrganizationId,
        " Too expensive ",
        Owner
    );

    private readonly Opportunity _opportunity = Opportunity.Create(Opened);
    private readonly IClientSnapshots _clients = Substitute.For<IClientSnapshots>();

    public ClosingHandlersTests() =>
        _clients
            .GetClientAsync(
                ClientNow.Id,
                OrganizationId.From(Opened.OrganizationId),
                Arg.Any<CancellationToken>()
            )
            .Returns(ClientNow);

    [Fact]
    public async Task Winning_tells_the_other_host_everything_the_delivery_needs()
    {
        AcceptOffer();

        // By the manager: the project still hears who sold it, not who clicked.
        var (reply, stored, sent) = await WinAsync(Win with { Actor = Manager });

        Assert.Equal(
            new OpportunityClosedAsWon(
                Opened.OpportunityId,
                Opened.OrganizationId,
                1,
                Manager.User,
                Clock.UtcNow
            ),
            reply
        );
        Assert.Same(reply, Assert.Single(stored));
        var message = Assert.IsType<OpportunityWon>(Assert.Single(sent));
        Assert.Equal(
            new OpportunityWon(
                Opened.OpportunityId,
                Opened.OrganizationId,
                "Online shop",
                ClientNow,
                Owner.User,
                1,
                PricingModel.TimeAndMaterials,
                message.Lines,
                null,
                Currency.PLN,
                44_400m,
                new DateOnly(2026, 4, 1),
                Clock.UtcNow
            ),
            message
        );
        Assert.Equal(
            [
                new WonOfferLine(WorkType.Development, 200, 180),
                new WonOfferLine(WorkType.Testing, 60, 140),
            ],
            message.Lines
        );
    }

    [Fact]
    public async Task Without_an_accepted_offer_it_cannot_be_won()
    {
        _opportunity.Apply(Offer);

        var thrown = await Assert.ThrowsAsync<BusinessRuleException>(() => WinAsync(Win));

        Assert.Equal(WinOpportunityHandler.NoAcceptedOfferMessage, thrown.Message);
    }

    [Fact]
    public void Losing_keeps_the_reason()
    {
        var (reply, stored) = LoseOpportunityHandler.Handle(Lose, _opportunity, Clock);

        Assert.Equal(
            new OpportunityClosedAsLost(
                Opened.OpportunityId,
                Opened.OrganizationId,
                "Too expensive",
                Owner.User,
                Clock.UtcNow
            ),
            reply
        );
        Assert.Same(reply, Assert.Single(stored));
    }

    [Theory]
    [InlineData(null, LostReason.RequiredMessage)]
    [InlineData("  ", LostReason.RequiredMessage)]
    public void Losing_needs_a_reason(string? reason, string message)
    {
        var thrown = Assert.Throws<ValidationException>(() =>
            LoseOpportunityHandler.Handle(Lose with { Reason = reason }, _opportunity, Clock)
        );

        Assert.Equal([message], thrown.Errors);
        Assert.Equal(
            LostReason.TooLongMessage,
            LostReason.TryCreate(new string('a', LostReason.MaxLength + 1)).Error
        );
    }

    [Theory]
    [InlineData(OpportunityStage.Won)]
    [InlineData(OpportunityStage.Lost)]
    public async Task Once_closed_nothing_can_change(OpportunityStage closed)
    {
        AcceptOffer();
        if (closed == OpportunityStage.Won)
            _opportunity.Apply((await WinAsync(Win)).Reply);
        else
            _opportunity.Apply(LoseOpportunityHandler.Handle(Lose, _opportunity, Clock).Item1);
        Assert.Equal(closed, _opportunity.Stage);

        var (id, organizationId) = (Opened.OpportunityId, Opened.OrganizationId);
        Action[] changes =
        [
            () =>
                ChangeOpportunityStageHandler.Handle(
                    new ChangeOpportunityStage(
                        id,
                        organizationId,
                        OpportunityStage.Lead,
                        OpportunityStage.Qualified,
                        Manager
                    ),
                    _opportunity,
                    Clock
                ),
            () =>
                DraftOfferHandler.Handle(
                    new DraftOffer(
                        id,
                        organizationId,
                        1,
                        PricingModel.FixedPrice,
                        [new OfferLineInput(WorkType.Design, 1, null)],
                        1,
                        Currency.EUR,
                        Manager
                    ),
                    _opportunity,
                    Clock
                ),
            () =>
                AcceptOfferHandler.Handle(
                    new AcceptOffer(id, organizationId, 1, Manager),
                    _opportunity,
                    Clock
                ),
            () => LoseOpportunityHandler.Handle(Lose, _opportunity, Clock),
        ];

        foreach (var change in changes)
            Assert.Equal(
                SalesAccess.ClosedMessage,
                Assert.Throws<BusinessRuleException>(change).Message
            );
        Assert.Equal(
            SalesAccess.ClosedMessage,
            (await Assert.ThrowsAsync<BusinessRuleException>(() => WinAsync(Win))).Message
        );
    }

    [Fact]
    public async Task Only_its_salesperson_or_a_manager_of_the_organization_closes_it()
    {
        AcceptOffer();

        await Assert.ThrowsAsync<ForbiddenException>(() => WinAsync(Win with { Actor = Other }));
        Assert.Throws<ForbiddenException>(() =>
            LoseOpportunityHandler.Handle(Lose with { Actor = Other }, _opportunity, Clock)
        );
        await Assert.ThrowsAsync<NotFoundException>(() =>
            WinAsync(Win with { OrganizationId = Guid.NewGuid(), Actor = Manager })
        );
        Assert.Throws<NotFoundException>(() =>
            LoseOpportunityHandler.Handle(
                Lose with
                {
                    OrganizationId = Guid.NewGuid(),
                    Actor = Manager,
                },
                _opportunity,
                Clock
            )
        );
    }

    private void AcceptOffer()
    {
        _opportunity.Apply(Offer);
        _opportunity.Apply(
            new OfferAccepted(
                Opened.OpportunityId,
                Opened.OrganizationId,
                1,
                Owner.User,
                Clock.UtcNow
            )
        );
    }

    private async Task<(
        OpportunityClosedAsWon Reply,
        Wolverine.Marten.Events Stored,
        Wolverine.OutgoingMessages Sent
    )> WinAsync(WinOpportunity command) =>
        await WinOpportunityHandler.HandleAsync(
            command,
            _opportunity,
            _clients,
            Clock,
            CancellationToken.None
        );
}
