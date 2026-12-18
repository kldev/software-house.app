using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.Sales.Domain.Tests.Opportunities;

public sealed class OfferTermsTests
{
    [Fact]
    public void Time_and_materials_is_worth_its_hours_times_rates()
    {
        var terms = OfferTerms.Create(
            PricingModel.TimeAndMaterials,
            [new(WorkType.Development, 200, 180), new(WorkType.Testing, 60, 140)],
            null,
            Currency.PLN
        );

        Assert.Equal(44_400m, terms.Total);
        Assert.Equal(Currency.PLN, terms.Currency);
        Assert.Null(terms.FixedAmount);
        Assert.Equal(
            [
                new OfferLine(WorkType.Development, 200, 180),
                new OfferLine(WorkType.Testing, 60, 140),
            ],
            terms.Lines
        );
    }

    [Fact]
    public void The_total_is_rounded_once_not_per_line()
    {
        // 0.0025 + 0.0025 = 0.005: rounded per line it would be nothing.
        var terms = OfferTerms.Create(
            PricingModel.TimeAndMaterials,
            [new(WorkType.Development, 0.05m, 0.05m), new(WorkType.Testing, 0.05m, 0.05m)],
            null,
            Currency.EUR
        );

        Assert.Equal(0.01m, terms.Total);
    }

    [Fact]
    public void Fixed_price_is_worth_its_amount_whatever_the_hours()
    {
        var terms = OfferTerms.Create(
            PricingModel.FixedPrice,
            [new(WorkType.Development, 300, null), new(WorkType.ProjectManagement, 40, null)],
            60_000,
            Currency.PLN
        );

        Assert.Equal(60_000m, terms.Total);
        Assert.Equal(60_000m, terms.FixedAmount);
    }

    [Fact]
    public void Every_error_names_the_field_of_the_form()
    {
        var thrown = Assert.Throws<ValidationException>(() =>
            OfferTerms.Create(
                PricingModel.TimeAndMaterials,
                [
                    new(WorkType.Development, 10, 100),
                    new(null, 0, null),
                    new(WorkType.Development, 10, 100),
                ],
                5,
                null
            )
        );

        Assert.NotNull(thrown.FieldErrors);
        Assert.Equal(
            [
                "currency",
                "fixedAmount",
                "lines[1].hourlyRate",
                "lines[1].hours",
                "lines[1].workType",
                "lines[2].workType",
            ],
            thrown.FieldErrors.Keys.Order(StringComparer.Ordinal)
        );
    }

    [Fact]
    public void Time_and_materials_needs_rates_and_takes_no_fixed_amount() =>
        AssertErrors(
            () =>
                OfferTerms.Create(
                    PricingModel.TimeAndMaterials,
                    [new(WorkType.Development, 0, null), new(WorkType.Testing, 1.001m, -1)],
                    100,
                    Currency.PLN
                ),
            OfferTerms.HoursMessage(1),
            OfferTerms.HourlyRateMessage(1),
            OfferTerms.HoursMessage(2),
            OfferTerms.HourlyRateMessage(2),
            OfferTerms.NoFixedAmountMessage
        );

    [Fact]
    public void Fixed_price_needs_its_amount_and_takes_no_rates() =>
        AssertErrors(
            () =>
                OfferTerms.Create(
                    PricingModel.FixedPrice,
                    [new(WorkType.Development, 10, 100)],
                    0,
                    Currency.PLN
                ),
            OfferTerms.NoHourlyRateMessage(1),
            OfferTerms.FixedAmountMessage
        );

    [Fact]
    public void A_work_type_is_listed_once() =>
        AssertErrors(
            () =>
                OfferTerms.Create(
                    PricingModel.FixedPrice,
                    [
                        new(WorkType.Development, 10, null),
                        new(WorkType.Testing, 5, null),
                        new(WorkType.Development, 20, null),
                    ],
                    100,
                    Currency.PLN
                ),
            OfferTerms.RepeatedWorkTypeMessage(WorkType.Development)
        );

    [Fact]
    public void An_empty_request_says_everything_that_is_missing() =>
        AssertErrors(
            () => OfferTerms.Create(null, null, null, null),
            OfferTerms.PricingModelMessage,
            OfferTerms.NoLinesMessage,
            OfferTerms.CurrencyMessage
        );

    [Fact]
    public void An_empty_line_is_reported_not_a_crash() =>
        AssertErrors(
            () => OfferTerms.Create(PricingModel.FixedPrice, [null], 100, Currency.EUR),
            OfferTerms.WorkTypeMessage(1),
            OfferTerms.HoursMessage(1)
        );

    private static void AssertErrors(Func<OfferTerms> create, params string[] expected) =>
        Assert.Equal(expected, Assert.Throws<ValidationException>(create).Errors);
}
