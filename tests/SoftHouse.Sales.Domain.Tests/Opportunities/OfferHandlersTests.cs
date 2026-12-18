using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.AcceptOffer;
using SoftHouse.Sales.Application.DraftOffer;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Sales.Domain.Tests.Opportunities;

/// <summary>Drafting versions of an offer and accepting one, without a database.</summary>
public sealed class OfferHandlersTests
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

    private static readonly DraftOffer First = new(
        Opened.OpportunityId,
        Opened.OrganizationId,
        null,
        PricingModel.TimeAndMaterials,
        [new OfferLineInput(WorkType.Development, 200, 180)],
        null,
        Currency.PLN,
        Owner
    );

    private static readonly AcceptOffer AcceptFirst = new(
        Opened.OpportunityId,
        Opened.OrganizationId,
        1,
        Owner
    );

    private readonly Opportunity _opportunity = Opportunity.Create(Opened);

    [Fact]
    public void Every_draft_is_the_next_version()
    {
        var first = Draft(First);
        var second = Draft(First with { PreviousVersion = 1, Actor = Manager });

        Assert.Equal(1, first.Version);
        Assert.Equal(36_000m, first.Total);
        Assert.Equal(Currency.PLN, first.Currency);
        Assert.Equal(Owner.User, first.DraftedBy);
        Assert.Equal(Clock.UtcNow, first.OccurredAt);
        Assert.Equal(2, second.Version);
        Assert.Equal(Manager.User, second.DraftedBy);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(2)]
    public void A_draft_based_on_another_version_is_a_conflict(int? previous)
    {
        Draft(First);

        var thrown = Assert.Throws<ConflictException>(() =>
            Draft(First with { PreviousVersion = previous })
        );

        Assert.Equal(DraftOfferHandler.NewerVersionMessage(1), thrown.Message);
    }

    [Fact]
    public void The_latest_version_is_accepted_and_ends_the_drafting()
    {
        Draft(First);
        Draft(First with { PreviousVersion = 1 });

        var accepted = Accept(AcceptFirst with { OfferVersion = 2 });

        Assert.Equal(
            new OfferAccepted(
                Opened.OpportunityId,
                Opened.OrganizationId,
                2,
                Owner.User,
                Clock.UtcNow
            ),
            accepted
        );
        Assert.Equal(
            DraftOfferHandler.AlreadyAcceptedMessage,
            Assert
                .Throws<BusinessRuleException>(() => Draft(First with { PreviousVersion = 2 }))
                .Message
        );
        Assert.Equal(
            AcceptOfferHandler.AlreadyAcceptedMessage,
            Assert
                .Throws<BusinessRuleException>(() => Accept(AcceptFirst with { OfferVersion = 2 }))
                .Message
        );
    }

    [Fact]
    public void An_older_version_cannot_be_accepted()
    {
        Draft(First);
        Draft(First with { PreviousVersion = 1 });

        var thrown = Assert.Throws<BusinessRuleException>(() => Accept(AcceptFirst));

        Assert.Equal(AcceptOfferHandler.NotLatestMessage, thrown.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void A_version_that_does_not_exist_is_not_found(int version)
    {
        Draft(First);

        Assert.Throws<NotFoundException>(() => Accept(AcceptFirst with { OfferVersion = version }));
    }

    [Fact]
    public void Another_salesperson_neither_drafts_nor_accepts()
    {
        Draft(First);

        Assert.Throws<ForbiddenException>(() => Draft(First with { Actor = Other }));
        Assert.Throws<ForbiddenException>(() => Accept(AcceptFirst with { Actor = Other }));
    }

    [Fact]
    public void Another_organization_finds_nothing()
    {
        Draft(First);
        var theirs = Guid.NewGuid();

        Assert.Throws<NotFoundException>(() =>
            Draft(First with { OrganizationId = theirs, Actor = Manager })
        );
        Assert.Throws<NotFoundException>(() =>
            Accept(AcceptFirst with { OrganizationId = theirs, Actor = Manager })
        );
    }

    private OfferDrafted Draft(DraftOffer command)
    {
        var (reply, stored) = DraftOfferHandler.Handle(command, _opportunity, Clock);
        Assert.Same(reply, Assert.Single(stored));
        _opportunity.Apply(reply);
        return reply;
    }

    private OfferAccepted Accept(AcceptOffer command)
    {
        var (reply, stored) = AcceptOfferHandler.Handle(command, _opportunity, Clock);
        Assert.Same(reply, Assert.Single(stored));
        _opportunity.Apply(reply);
        return reply;
    }
}
