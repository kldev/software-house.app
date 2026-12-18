using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;
using Wolverine.Attributes;

namespace SoftHouse.Sales.Contracts;

/// <summary>
/// A client bought what we offered: there is a project to deliver. It carries everything the delivery needs, because
/// the other host never asks Sales. A consumer recognizes a repeated delivery by <see cref="OpportunityId"/>.
/// <para>
/// A contract between hosts that are released separately: only add optional fields, and never change
/// <see cref="MessageName"/>, which stands in the message instead of the C# type name.
/// </para>
/// </summary>
/// <param name="Title">What was sold; a name for the project.</param>
/// <param name="FixedAmount">Only in a fixed price.</param>
/// <param name="Total">What the client pays by the accepted offer.</param>
[MessageIdentity(MessageName)]
public sealed record OpportunityWon(
    Guid OpportunityId,
    Guid OrganizationId,
    string Title,
    ClientSnapshot Client,
    UserRef Salesperson,
    int OfferVersion,
    PricingModel PricingModel,
    IReadOnlyList<WonOfferLine> Lines,
    decimal? FixedAmount,
    Currency Currency,
    decimal Total,
    DateOnly? PlannedStart,
    DateTimeOffset OccurredAt
)
{
    public const string MessageName = "sales.opportunity-won";

    /// <summary>Sales publishes here; every interested host binds a queue of its own.</summary>
    public const string Exchange = "sales.opportunity-won";

    /// <summary>
    /// The queue of Operations.Api. Sales declares it too, so a message sent before that host ever started waits there
    /// instead of vanishing in an exchange without queues.
    /// </summary>
    public const string OperationsQueue = "operations.opportunity-won";
}

/// <param name="HourlyRate">Null in a fixed price.</param>
public sealed record WonOfferLine(WorkType WorkType, decimal Hours, decimal? HourlyRate);
