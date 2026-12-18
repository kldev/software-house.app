using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel;

namespace SoftHouse.Sales.Application.Port;

/// <param name="WinRate">Percent of the closed ones that were won; null while none is closed.</param>
/// <param name="Stages">From Lead to Won. Lost is not one of them: see <see cref="SalesFunnelStage.LostAfter"/>.</param>
public sealed record SalesFunnel(
    int Opened,
    int Won,
    int Lost,
    decimal? WinRate,
    IReadOnlyList<SalesFunnelStage> Stages
)
{
    /// <summary>
    /// A stage counts as reached also when it was skipped on the way to a later one, so no stage is ever reached by
    /// more opportunities than the one before it.
    /// </summary>
    public static SalesFunnel From(IReadOnlyCollection<SalesFunnelGroup> groups)
    {
        var opened = groups.Sum(group => group.Count);
        var won = Count(group => group.Stage == OpportunityStage.Won);
        var lost = Count(group => group.Stage == OpportunityStage.Lost);
        return new SalesFunnel(
            opened,
            won,
            lost,
            won + lost == 0 ? null : Percent(won, won + lost),
            [
                .. Enum.GetValues<OpportunityStage>()
                    .Where(stage => stage != OpportunityStage.Lost)
                    .Select(Stage),
            ]
        );

        int Count(Func<SalesFunnelGroup, bool> condition) =>
            groups.Where(condition).Sum(group => group.Count);

        SalesFunnelStage Stage(OpportunityStage stage)
        {
            var reached = Count(group => group.FurthestStage >= stage);
            return new SalesFunnelStage(
                stage,
                reached,
                opened == 0 ? 0 : Percent(reached, opened),
                Count(group => group.Stage == stage),
                Count(group =>
                    group.Stage == OpportunityStage.Lost && group.FurthestStage == stage
                ),
                [
                    .. groups
                        .Where(group => group.Stage == stage)
                        .GroupBy(group => group.Currency)
                        .OrderBy(currency => currency.Key)
                        .Select(currency => new SalesFunnelValue(
                            currency.Sum(group => group.Value),
                            currency.Key
                        )),
                ]
            );
        }
    }

    private static decimal Percent(int part, int whole) => Math.Round(100m * part / whole, 1);
}

/// <param name="Reached">How many got to this stage or further, whatever happened to them later.</param>
/// <param name="ReachedPercent">Of all the opened ones.</param>
/// <param name="Current">How many are at this stage now.</param>
/// <param name="LostAfter">How many were lost and had got to this stage but no further.</param>
/// <param name="Values">What those at this stage now are worth, one sum for each currency.</param>
public sealed record SalesFunnelStage(
    OpportunityStage Stage,
    int Reached,
    decimal ReachedPercent,
    int Current,
    int LostAfter,
    IReadOnlyList<SalesFunnelValue> Values
);

public sealed record SalesFunnelValue(decimal Value, Currency Currency);

/// <summary>Opportunities that are alike for the report, already counted by the database.</summary>
public sealed record SalesFunnelGroup(
    OpportunityStage Stage,
    OpportunityStage FurthestStage,
    Currency Currency,
    int Count,
    decimal Value
);
