using Wolverine.Attributes;

namespace SoftHouse.Delivery.Contracts;

/// <summary>
/// Approved hours have used a notable part of what was sold: a reason to talk to the client about more. Sent once per
/// project and threshold; a consumer recognizes a repeated delivery by the two.
/// <para>
/// A contract between hosts that are released separately: only add optional fields, and never change
/// <see cref="MessageName"/>, which stands in the message instead of the C# type name.
/// </para>
/// </summary>
/// <param name="OpportunityId">The sale the project comes from.</param>
/// <param name="ThresholdPercent">80 or 100; the higher one when a single month passed both.</param>
/// <param name="UsedHours">More than the budget when it is exceeded.</param>
[MessageIdentity(MessageName)]
public sealed record ProjectBudgetThresholdReached(
    Guid ProjectId,
    Guid OpportunityId,
    Guid OrganizationId,
    string ProjectName,
    int ThresholdPercent,
    decimal UsedHours,
    decimal BudgetHours,
    DateTimeOffset OccurredAt
)
{
    private const string MessageName = "delivery.project-budget-threshold-reached";

    /// <summary>Delivery publishes here; every interested host binds a queue of its own.</summary>
    public const string Exchange = "delivery.project-budget-threshold-reached";

    /// <summary>
    /// The queue of Sales.Api. Operations declares it too, so a message sent while that host has never started waits
    /// there instead of vanishing in an exchange without queues.
    /// </summary>
    public const string SalesQueue = "sales.project-budget-threshold-reached";
}
