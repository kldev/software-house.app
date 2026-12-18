using JasperFx.Events;
using Marten;
using Marten.EntityFrameworkCore;
using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.Reports.ReadModel;

namespace SoftHouse.Delivery.Projections;

/// <summary>Fills the tables of the budget report from the projects' events, by the async daemon.</summary>
public sealed class ProjectBudgetProjection
    : EfCoreSingleStreamProjection<ProjectBudgetRow, Guid, ProjectBudgetDbContext>
{
    public override ProjectBudgetRow? ApplyEvent(
        ProjectBudgetRow? snapshot,
        Guid identity,
        IEvent @event,
        ProjectBudgetDbContext dbContext,
        IQuerySession session
    )
    {
        var row = @event.Data is ProjectPlanned planned ? NewRow(planned) : snapshot;
        if (row is null)
            return null;

        switch (@event.Data)
        {
            case ProjectStarted started:
                row.Status = nameof(ProjectStatus.Active);
                row.StartedAt = started.OccurredAt.ToUniversalTime();
                break;
            case ProjectPutOnHold:
                row.Status = nameof(ProjectStatus.OnHold);
                break;
            case ProjectResumed:
                row.Status = nameof(ProjectStatus.Active);
                break;
            case ProjectClosed closed:
                row.Status = nameof(ProjectStatus.Closed);
                row.ClosedAt = closed.OccurredAt.ToUniversalTime();
                break;
            case ProjectCancelled:
                row.Status = nameof(ProjectStatus.Cancelled);
                break;
            case HoursBooked booked:
                Book(row, booked);
                break;
        }

        row.UpdatedAt = @event.Timestamp.ToUniversalTime();
        return row;
    }

    private static ProjectBudgetRow NewRow(ProjectPlanned @event) =>
        new()
        {
            Id = @event.ProjectId,
            OrganizationId = @event.OrganizationId,
            Name = @event.Name,
            ClientName = @event.Client.Name,
            Status = nameof(ProjectStatus.Planned),
            PricingModel = @event.PricingModel.ToString(),
            BudgetHours = @event.Budget.Sum(line => line.Hours),
            Currency = @event.Currency.ToString(),
            Value = @event.Value,
            UsedValue = @event.PricingModel == SharedKernel.PricingModel.FixedPrice ? null : 0,
            PlannedAt = @event.OccurredAt.ToUniversalTime(),
            Lines =
            [
                .. @event.Budget.Select(line => new ProjectBudgetLineRow
                {
                    WorkType = line.WorkType.ToString(),
                    BudgetHours = line.Hours,
                    HourlyRate = line.HourlyRate,
                }),
            ],
        };

    private static void Book(ProjectBudgetRow row, HoursBooked @event)
    {
        foreach (var booked in @event.Lines)
        {
            var workType = booked.WorkType.ToString();
            var line = row.Lines.Find(line => line.WorkType == workType);
            if (line is null)
            {
                line = new ProjectBudgetLineRow { WorkType = workType };
                row.Lines.Add(line);
            }

            line.UsedHours += booked.Hours;
            row.UsedHours += booked.Hours;
            if (row.UsedValue is not null)
                row.UsedValue += booked.Hours * line.HourlyRate.GetValueOrDefault();
        }

        row.UsedPercent = BudgetUse.Percent(row.UsedHours, row.BudgetHours);
    }
}
