using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Projections;

/// <summary>
/// One opportunity with every version of its offer and its follow-ups. Built from the stream on each read, never stored: whoever has just
/// changed something sees it.
/// </summary>
/// <param name="ContactId">One of the client's contact people. May lead to nobody: they can be removed.</param>
public sealed record OpportunityDetails(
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
    DateTimeOffset OpenedAt,
    int? AcceptedOfferVersion,
    IReadOnlyList<OfferVersion> Offers,
    DateTimeOffset? ClosedAt,
    string? LostReason,
    IReadOnlyList<FollowUp> FollowUps,
    Guid? ContactId
)
{
    public static OpportunityDetails Create(OpportunityOpened @event) =>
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
            @event.OccurredAt,
            null,
            [],
            null,
            null,
            [],
            @event.ContactId
        );

    public OpportunityDetails Apply(OpportunityContactChosen @event) =>
        this with
        {
            ContactId = @event.ContactId,
        };

    public OpportunityDetails Apply(OpportunityStageChanged @event) =>
        this with
        {
            Stage = @event.To,
        };

    public OpportunityDetails Apply(OfferDrafted @event) =>
        this with
        {
            Offers =
            [
                .. Offers,
                new OfferVersion(
                    @event.Version,
                    @event.PricingModel,
                    @event.Lines,
                    @event.FixedAmount,
                    @event.Currency,
                    @event.Total,
                    @event.DraftedBy,
                    @event.OccurredAt
                ),
            ],
        };

    public OpportunityDetails Apply(OfferAccepted @event) =>
        this with
        {
            AcceptedOfferVersion = @event.Version,
        };

    public OpportunityDetails Apply(OpportunityClosedAsWon @event) =>
        this with
        {
            Stage = OpportunityStage.Won,
            ClosedAt = @event.OccurredAt,
        };

    public OpportunityDetails Apply(OpportunityClosedAsLost @event) =>
        this with
        {
            Stage = OpportunityStage.Lost,
            ClosedAt = @event.OccurredAt,
            LostReason = @event.Reason,
        };

    public OpportunityDetails Apply(FollowUpScheduled @event) =>
        this with
        {
            FollowUps =
            [
                .. FollowUps,
                new FollowUp(
                    @event.FollowUpId,
                    @event.Kind,
                    @event.DueAt,
                    @event.Note,
                    @event.ScheduledBy,
                    null
                ),
            ],
        };

    public OpportunityDetails Apply(FollowUpCompleted @event) =>
        this with
        {
            FollowUps =
            [
                .. FollowUps.Select(followUp =>
                    followUp.Id == @event.FollowUpId
                        ? followUp with
                        {
                            CompletedAt = @event.OccurredAt,
                        }
                        : followUp
                ),
            ],
        };
}

public sealed record OfferVersion(
    int Version,
    PricingModel PricingModel,
    IReadOnlyList<OfferLine> Lines,
    decimal? FixedAmount,
    Currency Currency,
    decimal Total,
    UserRef DraftedBy,
    DateTimeOffset DraftedAt
);

/// <param name="ScheduledBy">Null when the system did, because of the project's budget.</param>
/// <param name="CompletedAt">Null while it is still to be done.</param>
public sealed record FollowUp(
    Guid Id,
    FollowUpKind Kind,
    DateTimeOffset DueAt,
    string Note,
    UserRef? ScheduledBy,
    DateTimeOffset? CompletedAt
);
