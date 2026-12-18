using Microsoft.EntityFrameworkCore;
using SoftHouse.Delivery.Application.Port;
using SoftHouse.Delivery.Domain;
using SoftHouse.Reports.ReadModel;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Infrastructure.Query;

internal sealed class ProjectBudgetReport(ProjectBudgetDbContext reports) : IProjectBudgetReport
{
    public async Task<Slice<ProjectBudgetItem>> ListAsync(
        OrganizationId organizationId,
        ProjectBudgetFilter filter,
        PageRequest page,
        CancellationToken ct
    )
    {
        var query = reports
            .Projects.AsNoTracking()
            .Where(p => p.OrganizationId == organizationId.Value);
        if (filter.Status?.ToString() is { } status)
            query = query.Where(p => p.Status == status);
        if (filter.PricingModel?.ToString() is { } pricingModel)
            query = query.Where(p => p.PricingModel == pricingModel);

        var rows = await query
            .OrderByDescending(p => p.UsedPercent)
            .ThenByDescending(p => p.PlannedAt)
            .ThenBy(p => p.Id)
            .Skip(page.Skip)
            .Take(page.Take)
            .ToListAsync(ct);

        return page.ToSlice<ProjectBudgetItem>([.. rows.Select(ToItem)]);
    }

    private static ProjectBudgetItem ToItem(ProjectBudgetRow row) =>
        new(
            row.Id,
            row.Name,
            row.ClientName,
            Enum.Parse<ProjectStatus>(row.Status),
            Enum.Parse<PricingModel>(row.PricingModel),
            row.BudgetHours,
            row.UsedHours,
            row.UsedPercent,
            Enum.Parse<Currency>(row.Currency),
            row.Value,
            row.UsedValue,
            row.PlannedAt,
            row.StartedAt,
            row.ClosedAt,
            [
                .. row
                    .Lines.OrderBy(line => line.WorkType, StringComparer.Ordinal)
                    .Select(line => new ProjectBudgetItemLine(
                        Enum.Parse<WorkType>(line.WorkType),
                        line.BudgetHours,
                        line.HourlyRate,
                        line.UsedHours
                    )),
            ]
        );
}
