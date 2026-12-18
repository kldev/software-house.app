using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Validation;

namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>What an offer says: how the client pays, for which work, and how much it comes to.</summary>
public sealed record OfferTerms
{
    public const decimal MaxHours = 100_000m;
    public const decimal MaxHourlyRate = 100_000m;
    public const decimal MaxFixedAmount = 1_000_000_000m;

    public const string PricingModelMessage =
        "Pricing model must be TimeAndMaterials or FixedPrice.";
    public const string CurrencyMessage = "Currency must be EUR or PLN.";
    public const string NoLinesMessage = "An offer needs at least one line.";
    public const string FixedAmountMessage =
        "A fixed price needs an amount: positive, at most 1,000,000,000, with up to two decimal places.";
    public const string NoFixedAmountMessage =
        "Time and materials has no fixed amount; its value comes from hours and rates.";

    private OfferTerms(
        PricingModel pricingModel,
        IReadOnlyList<OfferLine> lines,
        decimal? fixedAmount,
        Currency currency
    )
    {
        PricingModel = pricingModel;
        Lines = lines;
        FixedAmount = fixedAmount;
        Currency = currency;
    }

    public PricingModel PricingModel { get; }

    public IReadOnlyList<OfferLine> Lines { get; }

    public decimal? FixedAmount { get; }

    public Currency Currency { get; }

    /// <summary>What the client would pay: the fixed amount, or hours times rates, rounded once at the end.</summary>
    public decimal Total =>
        FixedAmount
        ?? decimal.Round(
            Lines.Sum(line => line.Hours * line.HourlyRate.GetValueOrDefault()),
            2,
            MidpointRounding.AwayFromZero
        );

    public static string WorkTypeMessage(int line) =>
        $"Line {line}: work type must be one of the known values.";

    public static string HoursMessage(int line) =>
        $"Line {line}: hours must be positive, at most 100,000, with up to two decimal places.";

    public static string HourlyRateMessage(int line) =>
        $"Line {line}: hourly rate must be positive, at most 100,000, with up to two decimal places.";

    public static string NoHourlyRateMessage(int line) =>
        $"Line {line}: a fixed price has no hourly rates.";

    public static string RepeatedWorkTypeMessage(WorkType workType) =>
        $"{workType} is listed more than once.";

    /// <exception cref="ValidationException">With everything that is wrong, not only the first thing.</exception>
    public static OfferTerms Create(
        PricingModel? pricingModel,
        IReadOnlyList<OfferLineInput?>? lines,
        decimal? fixedAmount,
        Currency? currency
    )
    {
        var errors = new Errors();
        var model = pricingModel.GetValueOrDefault();
        errors.Require(Enum.IsDefined(model), PricingModelMessage, nameof(PricingModel));
        var checkedLines = CheckLines(errors, model, lines ?? []);
        if (model == PricingModel.FixedPrice)
            errors.Require(
                Amounts.IsValid(fixedAmount, MaxFixedAmount),
                FixedAmountMessage,
                nameof(FixedAmount)
            );
        else if (model == PricingModel.TimeAndMaterials)
            errors.Require(fixedAmount is null, NoFixedAmountMessage, nameof(FixedAmount));
        var checkedCurrency = currency.GetValueOrDefault();
        errors.Require(Enum.IsDefined(checkedCurrency), CurrencyMessage, nameof(Currency));
        errors.ThrowIfAny();
        return new OfferTerms(model, checkedLines, fixedAmount, checkedCurrency);
    }

    private static List<OfferLine> CheckLines(
        Errors errors,
        PricingModel model,
        IReadOnlyList<OfferLineInput?> inputs
    )
    {
        errors.Require(inputs.Count > 0, NoLinesMessage, nameof(Lines));
        var lines = new List<OfferLine>();
        foreach (var (index, input) in inputs.Index())
        {
            var number = index + 1;
            var workType = (input?.WorkType).GetValueOrDefault();
            errors.Require(
                Enum.IsDefined(workType),
                WorkTypeMessage(number),
                FieldOf(index, nameof(OfferLineInput.WorkType))
            );
            errors.Require(
                Amounts.IsValid(input?.Hours, MaxHours),
                HoursMessage(number),
                FieldOf(index, nameof(OfferLineInput.Hours))
            );
            if (model == PricingModel.TimeAndMaterials)
                errors.Require(
                    Amounts.IsValid(input?.HourlyRate, MaxHourlyRate),
                    HourlyRateMessage(number),
                    FieldOf(index, nameof(OfferLineInput.HourlyRate))
                );
            else if (model == PricingModel.FixedPrice)
                errors.Require(
                    input?.HourlyRate is null,
                    NoHourlyRateMessage(number),
                    FieldOf(index, nameof(OfferLineInput.HourlyRate))
                );
            lines.Add(
                new OfferLine(workType, (input?.Hours).GetValueOrDefault(), input?.HourlyRate)
            );
        }

        foreach (
            var repeated in lines
                .Where(line => Enum.IsDefined(line.WorkType))
                .CountBy(line => line.WorkType)
                .Where(count => count.Value > 1)
        )
            errors.Require(
                false,
                RepeatedWorkTypeMessage(repeated.Key),
                FieldOf(
                    lines.FindLastIndex(line => line.WorkType == repeated.Key),
                    nameof(OfferLineInput.WorkType)
                )
            );

        return lines;
    }

    private static string FieldOf(int line, string property) =>
        $"{nameof(Lines)}[{line}].{property}";
}

/// <summary>A line as somebody wrote it, not checked yet.</summary>
public sealed record OfferLineInput(WorkType? WorkType, decimal? Hours, decimal? HourlyRate);
