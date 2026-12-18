namespace SoftHouse.Sales.Reports.ReadModel;

/// <summary>
/// One opportunity in <c>reports.sales_funnel</c>. Meant to be read with plain SQL too, so names instead of numbers
/// stand for the stages and the currency.
/// </summary>
public sealed class SalesFunnelRow
{
    public Guid Id { get; init; }

    public Guid OrganizationId { get; init; }

    public string Title { get; init; } = "";

    public string ClientName { get; init; } = "";

    public string Salesperson { get; init; } = "";

    /// <summary>Where it is now.</summary>
    public string Stage { get; set; } = "";

    /// <summary>The furthest it ever got, also when it went back or was lost later; never Lost.</summary>
    public string FurthestStage { get; set; } = "";

    /// <summary>The estimate, and from the first offer on the total of the latest one.</summary>
    public decimal Value { get; set; }

    public string Currency { get; set; } = "";

    public DateTimeOffset OpenedAt { get; init; }

    public DateTimeOffset? ClosedAt { get; set; }

    /// <summary>When the last event in the row was stored.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
