using SoftHouse.ApiClient.Sales.Models;

namespace SoftHouse.Web.Features.Opportunities;

/// <summary>
/// The next version of an offer while somebody writes it. Every version is complete, so it starts as a copy of the
/// latest one. The API checks it; here is only what the form has to show.
/// </summary>
public sealed class OfferDraft
{
    private readonly List<Line> _lines;
    private readonly int? _previousVersion;

    public OfferDraft(OpportunityDetails deal)
    {
        var latest = deal.Offers?.MaxBy(offer => offer.Version);
        _previousVersion = latest?.Version;
        PricingModel = latest?.PricingModel ?? PricingModel.TimeAndMaterials;
        Currency = latest?.Currency ?? deal.Currency ?? Currency.PLN;
        FixedAmount = latest?.FixedAmount;
        _lines =
        [
            .. (latest?.Lines ?? []).Select(line => new Line
            {
                WorkType = line.WorkType,
                Hours = line.Hours,
                HourlyRate = line.HourlyRate,
            }),
        ];
        if (_lines.Count == 0)
            AddLine();
    }

    public PricingModel PricingModel { get; set; }

    public Currency Currency { get; set; }

    public decimal? FixedAmount { get; set; }

    public IReadOnlyList<Line> Lines => _lines;

    public int Version => _previousVersion.GetValueOrDefault() + 1;

    public bool IsFixedPrice => PricingModel == PricingModel.FixedPrice;

    /// <summary>Each kind of work is listed once, so there are never more lines than kinds.</summary>
    public bool CanAddLine => _lines.Count < Enum.GetValues<WorkType>().Length;

    /// <summary>What the client would pay, counted as the API does; null when it cannot be told yet.</summary>
    public decimal? Total
    {
        get
        {
            if (IsFixedPrice)
                return FixedAmount;
            try
            {
                return decimal.Round(
                    _lines.Sum(line =>
                        line.Hours.GetValueOrDefault() * line.HourlyRate.GetValueOrDefault()
                    ),
                    2,
                    MidpointRounding.AwayFromZero
                );
            }
            catch (OverflowException)
            {
                // Digits without end in a field; the API will say which one.
                return null;
            }
        }
    }

    public void AddLine() => _lines.Add(new Line());

    public void Remove(Line line) => _lines.Remove(line);

    /// <summary>The kinds of work this line can have: not those of the other lines.</summary>
    public IEnumerable<WorkType> WorkTypesFor(Line line) =>
        Enum.GetValues<WorkType>()
            .Where(workType =>
                _lines.TrueForAll(other => other == line || other.WorkType != workType)
            );

    /// <summary>
    /// Only what belongs to the chosen pricing: rates typed before switching to a fixed price stay in the form, in case
    /// somebody switches back, but are not sent.
    /// </summary>
    public DraftOfferRequest ToRequest() =>
        new()
        {
            PreviousVersion = _previousVersion,
            PricingModel = PricingModel,
            Currency = Currency,
            FixedAmount = IsFixedPrice ? FixedAmount : null,
            Lines =
            [
                .. _lines.Select(line => new OfferLineInput
                {
                    WorkType = line.WorkType,
                    Hours = line.Hours,
                    HourlyRate = IsFixedPrice ? null : line.HourlyRate,
                }),
            ],
        };

    public sealed class Line
    {
        public WorkType? WorkType { get; set; }

        public decimal? Hours { get; set; }

        public decimal? HourlyRate { get; set; }
    }
}
