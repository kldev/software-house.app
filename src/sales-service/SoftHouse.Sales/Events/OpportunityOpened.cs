using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

/// <summary>
/// A salesperson sees a chance to sell something to a client; the funnel starts at <see cref="OpportunityStage.Lead"/>.
/// </summary>
/// <param name="Client">As the client was called at that moment.</param>
/// <param name="Salesperson">Who opened it and leads it.</param>
/// <param name="ContactId">Whom to talk to at the client, when already known. The id only, as in
/// <see cref="OpportunityContactChosen"/>.</param>
public sealed record OpportunityOpened(
    Guid OpportunityId,
    Guid OrganizationId,
    string Title,
    ClientRef Client,
    UserRef Salesperson,
    ServiceKind ServiceKind,
    decimal EstimatedValue,
    Currency Currency,
    DateOnly? PlannedStart,
    DateTimeOffset OccurredAt,
    Guid? ContactId = null
);
