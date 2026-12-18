using Marten;
using NSubstitute;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Application.RegisterClient;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Sales.Domain.Tests.Clients;

public sealed class RegisterClientHandlerTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 2, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly RegisterClient Valid = new(
        Guid.NewGuid(),
        " Acme  Robotics ",
        "pl 000-000-00-00",
        Industry.Manufacturing,
        new UserRef(Guid.NewGuid(), "Test Seller")
    );

    private readonly IDocumentSession _session = Substitute.For<IDocumentSession>();
    private readonly IClientReservations _reservations = Substitute.For<IClientReservations>();

    public RegisterClientHandlerTests() => Taken(name: false, taxId: false);

    [Fact]
    public async Task Registers_the_client_with_normalized_values_its_author_and_time()
    {
        var registered = await HandleAsync(Valid);

        Assert.Equal(
            new ClientRegistered(
                registered.ClientId,
                Valid.OrganizationId,
                "Acme Robotics",
                "PL0000000000",
                Industry.Manufacturing,
                Valid.RegisteredBy,
                Clock.UtcNow
            ),
            registered
        );
        Assert.NotEqual(Guid.Empty, registered.ClientId);
        _session.Events.Received(1).StartStream<Client>(registered.ClientId, registered);
        _reservations
            .Received(1)
            .Reserve(
                OrganizationId.From(Valid.OrganizationId),
                ClientId.From(registered.ClientId),
                ClientName.Create("Acme Robotics"),
                TaxId.Create("PL0000000000")
            );
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Tax_id_and_industry_are_optional(string? taxId)
    {
        var registered = await HandleAsync(Valid with { TaxId = taxId, Industry = null });

        Assert.Null(registered.TaxId);
        Assert.Null(registered.Industry);
    }

    [Fact]
    public async Task Every_invalid_field_is_reported_at_once_and_nothing_is_reserved()
    {
        var thrown = await Assert.ThrowsAsync<ValidationException>(() =>
            HandleAsync(Valid with { Name = "", TaxId = "12", Industry = (Industry)99 })
        );

        Assert.Equal(
            [
                ClientName.RequiredMessage,
                TaxId.InvalidMessage,
                RegisterClientHandler.UnknownIndustryMessage,
            ],
            thrown.Errors
        );
        AssertNothingWritten();
    }

    [Theory]
    [InlineData(true, false, RegisterClientHandler.NameTakenMessage)]
    [InlineData(false, true, RegisterClientHandler.TaxIdTakenMessage)]
    [InlineData(
        true,
        true,
        RegisterClientHandler.NameTakenMessage + " " + RegisterClientHandler.TaxIdTakenMessage
    )]
    public async Task A_duplicate_is_a_conflict_that_says_what_is_taken(
        bool name,
        bool taxId,
        string message
    )
    {
        Taken(name, taxId);

        var thrown = await Assert.ThrowsAsync<ConflictException>(() => HandleAsync(Valid));

        Assert.Equal(message, thrown.Message);
        AssertNothingWritten();
    }

    private Task<ClientRegistered> HandleAsync(RegisterClient command) =>
        RegisterClientHandler.HandleAsync(
            command,
            _session,
            _reservations,
            Clock,
            CancellationToken.None
        );

    private void Taken(bool name, bool taxId) =>
        _reservations
            .FindTakenAsync(
                Arg.Any<OrganizationId>(),
                Arg.Any<ClientName>(),
                Arg.Any<TaxId?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new TakenClientKeys(name, taxId));

    private void AssertNothingWritten()
    {
        _session
            .Events.DidNotReceiveWithAnyArgs()
            .StartStream<Client>(Guid.Empty, Array.Empty<object>());
        _reservations
            .DidNotReceiveWithAnyArgs()
            .Reserve(OrganizationId.New(), ClientId.New(), null!, null);
    }
}
