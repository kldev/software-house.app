namespace SoftHouse.Web.Features.Opportunities;

/// <summary>When the opportunities of the report were opened.</summary>
public enum FunnelPeriod
{
    ThisQuarter,
    ThisYear,
}

public static class FunnelPeriods
{
    public static DateOnly FirstDay(this FunnelPeriod period, DateOnly today) =>
        period == FunnelPeriod.ThisQuarter
            ? new DateOnly(today.Year, (today.Month - 1) / 3 * 3 + 1, 1)
            : new DateOnly(today.Year, 1, 1);
}
