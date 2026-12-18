using SoftHouse.Delivery.Events;
using SoftHouse.Delivery.Projections;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Domain.Tests.Projects;

public sealed class BudgetUseTests
{
    private static readonly DateTimeOffset Now = new(2026, 4, 2, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Id = Guid.NewGuid();
    private static readonly Guid Organization = Guid.NewGuid();

    [Fact]
    public void Approved_hours_use_up_the_budget_of_their_kind_of_work()
    {
        var project = Planned(PricingModel.TimeAndMaterials, 180, 140)
            .Apply(Booked((WorkType.Development, 160)))
            .Apply(Booked((WorkType.Development, 10), (WorkType.Testing, 38)));

        Assert.Equal(
            [
                new BudgetUse(WorkType.Development, 200, 180, 170),
                new BudgetUse(WorkType.Testing, 60, 140, 38),
            ],
            project.Budget
        );
        Assert.Equal([85m, 63.3m], project.Budget.Select(line => line.UsedPercent));
        Assert.Equal((208m, 80m), (project.UsedHours, project.UsedPercent));
        Assert.Equal(170 * 180 + 38 * 140, project.UsedValue);
    }

    [Fact]
    public void A_budget_can_be_exceeded()
    {
        var project = Planned(PricingModel.TimeAndMaterials, 180, 140)
            .Apply(Booked((WorkType.Testing, 265)));

        Assert.Equal(101.9m, project.UsedPercent);
    }

    [Fact]
    public void Used_hours_of_a_fixed_price_have_no_value()
    {
        var project = Planned(PricingModel.FixedPrice, null, null)
            .Apply(Booked((WorkType.Development, 8)));

        Assert.Equal(8, project.UsedHours);
        Assert.Null(project.UsedValue);
    }

    private static ProjectDetails Planned(
        PricingModel pricingModel,
        decimal? development,
        decimal? testing
    ) =>
        ProjectDetails.Create(
            new ProjectPlanned(
                Id,
                Organization,
                Id,
                "Online shop",
                new ClientRef(Guid.NewGuid(), "Acme"),
                new UserRef(Guid.NewGuid(), "Seller"),
                pricingModel,
                [
                    new BudgetLine(WorkType.Development, 200, development),
                    new BudgetLine(WorkType.Testing, 60, testing),
                ],
                null,
                Currency.PLN,
                44_400m,
                null,
                Now
            )
        );

    private static HoursBooked Booked(params (WorkType WorkType, decimal Hours)[] lines) =>
        new(
            Id,
            Organization,
            Guid.NewGuid(),
            1,
            new UserRef(Guid.NewGuid(), "Dev"),
            new DateOnly(2026, 3, 1),
            [.. lines.Select(line => new BookedHours(line.WorkType, line.Hours))],
            Now
        );
}
