using JasperFx.Events;
using Marten;
using Marten.EntityFrameworkCore;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.Sales.Reports.ReadModel;

namespace SoftHouse.Sales.Projections;

/// <summary>Fills the table of the funnel report from the opportunities' events, by the async daemon.</summary>
public sealed class SalesFunnelProjection
    : EfCoreSingleStreamProjection<SalesFunnelRow, Guid, SalesFunnelDbContext>
{
    public override SalesFunnelRow? ApplyEvent(
        SalesFunnelRow? snapshot,
        Guid identity,
        IEvent @event,
        SalesFunnelDbContext dbContext,
        IQuerySession session
    )
    {
        var row = @event.Data is OpportunityOpened opened ? NewRow(opened) : snapshot;
        if (row is null)
            return null;

        switch (@event.Data)
        {
            case OpportunityStageChanged changed:
                MoveTo(row, changed.To);
                break;
            case OfferDrafted drafted:
                row.Value = drafted.Total;
                row.Currency = drafted.Currency.ToString();
                break;
            case OpportunityClosedAsWon won:
                MoveTo(row, OpportunityStage.Won);
                row.ClosedAt = won.OccurredAt.ToUniversalTime();
                break;
            case OpportunityClosedAsLost lost:
                // The furthest stage stays: it says where the opportunity fell out of the funnel.
                row.Stage = nameof(OpportunityStage.Lost);
                row.ClosedAt = lost.OccurredAt.ToUniversalTime();
                break;
        }

        row.UpdatedAt = @event.Timestamp.ToUniversalTime();
        return row;
    }

    private static SalesFunnelRow NewRow(OpportunityOpened @event) =>
        new()
        {
            Id = @event.OpportunityId,
            OrganizationId = @event.OrganizationId,
            // The first events were stored before opportunities had titles.
            // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract - not in old events
            Title = @event.Title ?? "",
            ClientName = @event.Client.Name,
            Salesperson = @event.Salesperson.DisplayName,
            Stage = nameof(OpportunityStage.Lead),
            FurthestStage = nameof(OpportunityStage.Lead),
            Value = @event.EstimatedValue,
            Currency = @event.Currency.ToString(),
            OpenedAt = @event.OccurredAt.ToUniversalTime(),
        };

    private static void MoveTo(SalesFunnelRow row, OpportunityStage stage)
    {
        row.Stage = stage.ToString();
        if (stage > Enum.Parse<OpportunityStage>(row.FurthestStage))
            row.FurthestStage = row.Stage;
    }
}
