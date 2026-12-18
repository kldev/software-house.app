using Marten;
using NSubstitute;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.ChooseOpportunityContact;
using SoftHouse.Sales.Documents;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Sales.Domain.Tests.Opportunities;

public sealed class ChooseOpportunityContactHandlerTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 2, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly SalesActor Owner = new(new UserRef(Guid.NewGuid(), "Seller"), false);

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

    private static readonly ClientContact Jo = new(
        Guid.NewGuid(),
        Opened.OrganizationId,
        Opened.Client.Id,
        "Jo Example",
        "jo@example.com",
        null
    );

    private static readonly ChooseOpportunityContact Valid = new(
        Opened.OpportunityId,
        Opened.OrganizationId,
        Jo.Id,
        Owner
    );

    private readonly Opportunity _opportunity = Opportunity.Create(Opened);
    private readonly IDocumentSession _session = Substitute.For<IDocumentSession>();

    [Fact]
    public async Task Keeps_the_id_and_who_chose()
    {
        Stored(Jo);

        Assert.Equal(
            new OpportunityContactChosen(
                Opened.OpportunityId,
                Opened.OrganizationId,
                Jo.Id,
                Owner.User,
                Clock.UtcNow
            ),
            await ChooseAsync(Valid)
        );
    }

    [Fact]
    public async Task Nobody_can_be_chosen_too() =>
        Assert.Null((await ChooseAsync(Valid with { ContactId = null })).ContactId);

    [Fact]
    public async Task Somebody_from_another_client_or_organization_is_not_found()
    {
        Stored(Jo with { ClientId = Guid.NewGuid() });
        await Assert.ThrowsAsync<NotFoundException>(() => ChooseAsync(Valid));

        Stored(Jo with { OrganizationId = Guid.NewGuid() });
        await Assert.ThrowsAsync<NotFoundException>(() => ChooseAsync(Valid));
    }

    [Fact]
    public async Task A_closed_opportunity_keeps_its_contact()
    {
        Stored(Jo);
        _opportunity.Apply(
            new OpportunityClosedAsLost(
                Opened.OpportunityId,
                Opened.OrganizationId,
                "Too expensive",
                Owner.User,
                Clock.UtcNow
            )
        );

        await Assert.ThrowsAsync<BusinessRuleException>(() => ChooseAsync(Valid));
    }

    private void Stored(ClientContact contact) =>
        _session.LoadAsync<ClientContact>(Jo.Id, Arg.Any<CancellationToken>()).Returns(contact);

    private async Task<OpportunityContactChosen> ChooseAsync(ChooseOpportunityContact command)
    {
        var (chosen, appended) = await ChooseOpportunityContactHandler.HandleAsync(
            command,
            _opportunity,
            _session,
            Clock,
            CancellationToken.None
        );
        Assert.Equal([chosen], appended);
        return chosen;
    }
}
