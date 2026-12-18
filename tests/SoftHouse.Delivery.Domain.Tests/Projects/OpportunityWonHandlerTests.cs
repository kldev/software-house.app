using JasperFx.Events;
using Marten;
using NSubstitute;
using SoftHouse.Delivery.Events;
using SoftHouse.Delivery.Integration;
using SoftHouse.Delivery.Projections;
using SoftHouse.Sales.Contracts;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Time;
using IEventStoreOperations = Marten.Events.IEventStoreOperations;

namespace SoftHouse.Delivery.Domain.Tests.Projects;

public sealed class OpportunityWonHandlerTests
{
    private static readonly FixedClock Clock = new(
        new DateTimeOffset(2026, 3, 2, 9, 30, 0, TimeSpan.Zero)
    );

    private static readonly OpportunityWon TimeAndMaterials = new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        "Online shop",
        new ClientSnapshot(Guid.NewGuid(), "Acme", "0000000000"),
        new UserRef(Guid.NewGuid(), "Seller"),
        2,
        PricingModel.TimeAndMaterials,
        [
            new WonOfferLine(WorkType.Development, 200, 180),
            new WonOfferLine(WorkType.Testing, 60, 140),
        ],
        null,
        Currency.PLN,
        44_400m,
        new DateOnly(2026, 4, 1),
        Clock.UtcNow.AddMinutes(-5)
    );

    private static readonly OpportunityWon FixedPrice = TimeAndMaterials with
    {
        PricingModel = PricingModel.FixedPrice,
        Lines =
        [
            new WonOfferLine(WorkType.Development, 300, null),
            new WonOfferLine(WorkType.ProjectManagement, 40, null),
        ],
        FixedAmount = 60_000m,
        Total = 60_000m,
    };

    private readonly IDocumentSession _session = Substitute.For<IDocumentSession>();
    private readonly IEventStoreOperations _events = Substitute.For<IEventStoreOperations>();

    public OpportunityWonHandlerTests() => _session.Events.Returns(_events);

    [Fact]
    public async Task Plans_a_project_with_what_was_sold()
    {
        var planned = await PlanAsync(TimeAndMaterials);

        Assert.Equal(
            new ProjectPlanned(
                TimeAndMaterials.OpportunityId,
                TimeAndMaterials.OrganizationId,
                TimeAndMaterials.OpportunityId,
                "Online shop",
                new ClientRef(TimeAndMaterials.Client.Id, "Acme"),
                TimeAndMaterials.Salesperson,
                PricingModel.TimeAndMaterials,
                planned.Budget,
                null,
                Currency.PLN,
                44_400m,
                new DateOnly(2026, 4, 1),
                Clock.UtcNow
            ),
            planned
        );
        Assert.Equal(
            [
                new BudgetLine(WorkType.Development, 200, 180),
                new BudgetLine(WorkType.Testing, 60, 140),
            ],
            planned.Budget
        );
        Assert.Equal(260, ProjectDetails.Create(planned).BudgetHours);
        Assert.Equal(ProjectStatus.Planned, Project.Create(planned).Status);
    }

    [Fact]
    public async Task A_fixed_price_keeps_its_amount_and_the_estimated_hours()
    {
        var planned = await PlanAsync(FixedPrice);

        Assert.Equal((60_000m, 60_000m), (planned.FixedAmount, planned.Value));
        Assert.All(planned.Budget, line => Assert.Null(line.HourlyRate));
        Assert.Equal(340, ProjectDetails.Create(planned).BudgetHours);
    }

    [Fact]
    public async Task A_repeated_message_changes_nothing()
    {
        _events
            .FetchStreamStateAsync(TimeAndMaterials.OpportunityId, Arg.Any<CancellationToken>())
            .Returns(new StreamState());

        await HandleAsync(TimeAndMaterials);

        Assert.Empty(Started());
    }

    private async Task<ProjectPlanned> PlanAsync(OpportunityWon message)
    {
        await HandleAsync(message);
        return Assert.Single(Started());
    }

    private Task HandleAsync(OpportunityWon message) =>
        OpportunityWonHandler.HandleAsync(message, _session, Clock, CancellationToken.None);

    private IReadOnlyList<ProjectPlanned> Started() =>
        [
            .. _events
                .ReceivedCalls()
                .Where(call =>
                    call.GetMethodInfo().Name == nameof(IEventStoreOperations.StartStream)
                )
                .SelectMany(call => call.GetArguments().OfType<object[]>().Single())
                .Cast<ProjectPlanned>(),
        ];
}
