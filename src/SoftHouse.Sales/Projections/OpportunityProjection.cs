using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Projections;

/// <summary>An opportunity as the list shows it, kept by the async daemon.</summary>
public sealed record OpportunityProjection(
    Guid Id,
    Guid OrganizationId,
    string Title,
    ClientRef Client,
    UserRef Salesperson,
    ServiceKind ServiceKind,
    OpportunityStage Stage,
    decimal EstimatedValue,
    Currency Currency,
    DateOnly? PlannedStart,
    DateTimeOffset OpenedAt
)
{
    public static OpportunityProjection Create(OpportunityOpened @event) =>
        new(
            @event.OpportunityId,
            @event.OrganizationId,
            @event.Title,
            @event.Client,
            @event.Salesperson,
            @event.ServiceKind,
            OpportunityStage.Lead,
            @event.EstimatedValue,
            @event.Currency,
            @event.PlannedStart,
            @event.OccurredAt
        );

    public OpportunityProjection Apply(OpportunityStageChanged @event) =>
        this with
        {
            Stage = @event.To,
        };

    public OpportunityProjection Apply(OpportunityClosedAsWon _) =>
        this with
        {
            Stage = OpportunityStage.Won,
        };

    public OpportunityProjection Apply(OpportunityClosedAsLost _) =>
        this with
        {
            Stage = OpportunityStage.Lost,
        };
}
