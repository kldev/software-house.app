using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Domain.Tests.Projects;

public sealed class BudgetThresholdTests
{
    private static readonly DateTimeOffset Now = new(2026, 4, 2, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Id = Guid.NewGuid();
    private static readonly Guid Organization = Guid.NewGuid();

    /// <summary>200 and 60 hours were sold.</summary>
    private readonly Project _project = Project.Create(
        new ProjectPlanned(
            Id,
            Organization,
            Id,
            "Online shop",
            new ClientRef(Guid.NewGuid(), "Acme"),
            new UserRef(Guid.NewGuid(), "Seller"),
            PricingModel.TimeAndMaterials,
            [
                new BudgetLine(WorkType.Development, 200, 180),
                new BudgetLine(WorkType.Testing, 60, 140),
            ],
            null,
            Currency.PLN,
            44_400m,
            null,
            Now
        )
    );

    [Theory]
    [InlineData(207.75, null)]
    [InlineData(208, 80)]
    [InlineData(259.75, 80)]
    [InlineData(260, 100)]
    [InlineData(400, 100)]
    public void The_first_hours_reach_at_most_one_threshold(double hours, int? threshold) =>
        Assert.Equal(threshold, _project.ThresholdReachedWith((decimal)hours));

    [Fact]
    public void Each_threshold_is_reached_once()
    {
        Assert.Null(Book(160));
        Assert.Equal(80, Book(60));
        Assert.Null(Book(8));
        Assert.Equal(100, Book(37));
        Assert.Null(Book(50));
    }

    [Fact]
    public void A_threshold_that_was_jumped_over_is_not_reported_later()
    {
        Assert.Equal(100, Book(265));
        Assert.Null(Book(1));
    }

    [Fact]
    public void A_correction_back_and_forth_does_not_reach_it_again()
    {
        Assert.Equal(80, Book(210));
        Assert.Null(Book(-10));
        Assert.Equal(200, _project.UsedHours);
        Assert.Null(Book(10));
    }

    private int? Book(decimal hours)
    {
        var threshold = _project.ThresholdReachedWith(hours);
        _project.Apply(
            new HoursBooked(
                Id,
                Organization,
                Guid.NewGuid(),
                1,
                new UserRef(Guid.NewGuid(), "Dev"),
                new DateOnly(2026, 3, 1),
                [new BookedHours(WorkType.Development, hours)],
                Now
            )
        );
        if (threshold is { } percent)
            _project.Apply(
                new BudgetThresholdReached(
                    Id,
                    Organization,
                    percent,
                    _project.UsedHours,
                    _project.BudgetHours,
                    Now
                )
            );
        return threshold;
    }
}
