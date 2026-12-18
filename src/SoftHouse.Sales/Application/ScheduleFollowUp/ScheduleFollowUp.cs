using SoftHouse.Sales.Domain;

namespace SoftHouse.Sales.Application.ScheduleFollowUp;

public sealed record ScheduleFollowUp(
    Guid OpportunityId,
    Guid OrganizationId,
    FollowUpKind? Kind,
    DateTimeOffset? DueAt,
    string? Note,
    SalesActor Actor
);
