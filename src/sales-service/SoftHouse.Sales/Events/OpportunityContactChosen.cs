using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

/// <summary>Whom to talk to about this opportunity. The id only: the name and the address can still be removed.</summary>
/// <param name="ContactId">Null when nobody any more.</param>
public sealed record OpportunityContactChosen(
    Guid OpportunityId,
    Guid OrganizationId,
    Guid? ContactId,
    UserRef ChosenBy,
    DateTimeOffset OccurredAt
);
