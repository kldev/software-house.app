using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

public sealed record OpportunityStageChanged(
    Guid OpportunityId,
    Guid OrganizationId,
    OpportunityStage From,
    OpportunityStage To,
    UserRef ChangedBy,
    DateTimeOffset OccurredAt
);
