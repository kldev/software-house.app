using SoftHouse.ApiClient.Sales.Models;
using SoftHouse.Web.Features.Opportunities;

namespace SoftHouse.Web.Tests;

public sealed class OfferDraftTests
{
    [Fact]
    public void The_first_version_starts_empty_in_the_currency_of_the_deal()
    {
        var draft = new OfferDraft(new OpportunityDetails { Currency = Currency.EUR, Offers = [] });

        Assert.Equal(1, draft.Version);
        Assert.Equal(Currency.EUR, draft.Currency);
        Assert.Null(Assert.Single(draft.Lines).WorkType);
        Assert.Null(draft.ToRequest().PreviousVersion);
    }

    [Fact]
    public void The_next_version_starts_as_a_copy_of_the_latest()
    {
        var draft = Next(
            Version(2, WorkType.Development, 20, 150),
            Version(1, WorkType.Design, 10, 100)
        );

        var request = draft.ToRequest();
        Assert.Equal(3, draft.Version);
        Assert.Equal(2, request.PreviousVersion);
        var line = Assert.Single(request.Lines!);
        Assert.Equal(WorkType.Development, line.WorkType);
        Assert.Equal(20, line.Hours);
        Assert.Equal(150, line.HourlyRate);
    }

    [Fact]
    public void The_total_is_hours_times_rates_rounded_once()
    {
        var draft = Next(Version(1, WorkType.Development, 0.5m, 0.01m));
        Add(draft, WorkType.Testing, 0.5m, 0.01m);

        Assert.Equal(0.01m, draft.Total);
    }

    [Fact]
    public void A_fixed_price_sends_the_amount_and_no_rates()
    {
        var draft = Next(Version(1, WorkType.Development, 20, 150));
        draft.PricingModel = PricingModel.FixedPrice;
        draft.FixedAmount = 5000;

        var request = draft.ToRequest();
        Assert.Equal(5000, draft.Total);
        Assert.Equal(5000, request.FixedAmount);
        Assert.Null(Assert.Single(request.Lines!).HourlyRate);
    }

    [Fact]
    public void Switching_back_to_time_and_materials_keeps_the_rates_and_drops_the_amount()
    {
        var draft = Next(Version(1, WorkType.Development, 20, 150));
        draft.PricingModel = PricingModel.FixedPrice;
        draft.FixedAmount = 5000;
        draft.PricingModel = PricingModel.TimeAndMaterials;

        var request = draft.ToRequest();
        Assert.Equal(3000, draft.Total);
        Assert.Null(request.FixedAmount);
        Assert.Equal(150, Assert.Single(request.Lines!).HourlyRate);
    }

    [Fact]
    public void A_kind_of_work_is_offered_to_one_line_only()
    {
        var draft = Next(Version(1, WorkType.Development, 20, 150));
        draft.AddLine();

        Assert.Contains(WorkType.Development, draft.WorkTypesFor(draft.Lines[0]));
        Assert.DoesNotContain(WorkType.Development, draft.WorkTypesFor(draft.Lines[1]));
    }

    [Fact]
    public void There_are_no_more_lines_than_kinds_of_work()
    {
        var draft = new OfferDraft(new OpportunityDetails());
        while (draft.CanAddLine)
            draft.AddLine();

        Assert.Equal(Enum.GetValues<WorkType>().Length, draft.Lines.Count);
    }

    [Fact]
    public void Numbers_too_big_to_multiply_have_no_total()
    {
        var draft = Next(Version(1, WorkType.Development, decimal.MaxValue, 2));

        Assert.Null(draft.Total);
    }

    private static OfferDraft Next(params List<OfferVersion> versions) =>
        new(new OpportunityDetails { Currency = Currency.PLN, Offers = versions });

    private static OfferVersion Version(
        int number,
        WorkType workType,
        decimal hours,
        decimal rate
    ) =>
        new()
        {
            Version = number,
            PricingModel = PricingModel.TimeAndMaterials,
            Currency = Currency.PLN,
            Lines =
            [
                new OfferLine
                {
                    WorkType = workType,
                    Hours = hours,
                    HourlyRate = rate,
                },
            ],
        };

    private static void Add(OfferDraft draft, WorkType workType, decimal hours, decimal rate)
    {
        draft.AddLine();
        var line = draft.Lines[^1];
        line.WorkType = workType;
        line.Hours = hours;
        line.HourlyRate = rate;
    }
}
