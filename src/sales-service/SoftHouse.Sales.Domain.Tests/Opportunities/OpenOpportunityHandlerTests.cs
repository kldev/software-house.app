using Marten;
using NSubstitute;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.OpenOpportunity;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Sales.Domain.Tests.Opportunities;

public sealed class OpenOpportunityHandlerTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 2, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly ClientSnapshot Acme = new(Guid.NewGuid(), "Acme", "0000000000");

    private static readonly OpenOpportunity Valid = new(
        Guid.NewGuid(),
        " Online shop ",
        Acme.Id,
        ServiceKind.WebApplication,
        44_400m,
        Currency.PLN,
        new DateOnly(2026, 4, 1),
        new SalesActor(new UserRef(Guid.NewGuid(), "Test Seller"), IsManager: false)
    );

    private readonly IDocumentSession _session = Substitute.For<IDocumentSession>();
    private readonly IClientSnapshots _clients = Substitute.For<IClientSnapshots>();

    public OpenOpportunityHandlerTests() =>
        _clients
            .GetClientAsync(
                Acme.Id,
                OrganizationId.From(Valid.OrganizationId),
                Arg.Any<CancellationToken>()
            )
            .Returns(Acme);

    [Fact]
    public async Task Opens_it_for_the_client_and_gives_it_to_the_caller()
    {
        var opened = await HandleAsync(Valid);

        Assert.Equal(
            new OpportunityOpened(
                opened.OpportunityId,
                Valid.OrganizationId,
                "Online shop",
                Acme.ToRef(),
                Valid.Actor.User,
                ServiceKind.WebApplication,
                44_400m,
                Currency.PLN,
                new DateOnly(2026, 4, 1),
                Clock.UtcNow
            ),
            opened
        );
        _session.Events.Received(1).StartStream<Opportunity>(opened.OpportunityId, opened);
    }

    [Fact]
    public async Task A_client_that_is_not_ours_is_not_found()
    {
        var thrown = await Assert.ThrowsAsync<NotFoundException>(() =>
            HandleAsync(Valid with { OrganizationId = Guid.NewGuid() })
        );

        Assert.Equal($"Client {Acme.Id} was not found.", thrown.Message);
        AssertNothingWritten();
    }

    [Fact]
    public async Task Every_invalid_field_is_reported_at_once()
    {
        var thrown = await Assert.ThrowsAsync<ValidationException>(() =>
            HandleAsync(
                Valid with
                {
                    Title = " ",
                    ClientId = Guid.Empty,
                    ServiceKind = null,
                    EstimatedValue = null,
                    Currency = null,
                }
            )
        );

        Assert.Equal(
            [
                OpportunityTitle.RequiredMessage,
                OpenOpportunityHandler.ClientRequiredMessage,
                OpenOpportunityHandler.ServiceKindMessage,
                EstimatedValue.InvalidMessage,
                OpenOpportunityHandler.CurrencyMessage,
            ],
            thrown.Errors
        );
        AssertNothingWritten();
    }

    private Task<OpportunityOpened> HandleAsync(OpenOpportunity command) =>
        OpenOpportunityHandler.HandleAsync(
            command,
            _session,
            _clients,
            Clock,
            CancellationToken.None
        );

    private void AssertNothingWritten() =>
        _session
            .Events.DidNotReceiveWithAnyArgs()
            .StartStream<Opportunity>(Guid.Empty, Array.Empty<object>());
}
