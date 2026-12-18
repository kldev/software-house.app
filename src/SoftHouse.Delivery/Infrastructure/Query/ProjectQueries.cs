using Marten;
using SoftHouse.Delivery.Application.Port;
using SoftHouse.Delivery.Projections;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Infrastructure.Query;

internal sealed class ProjectQueries(IQuerySession session) : IProjectQueries
{
    public async Task<Slice<ProjectListItem>> ListAsync(
        OrganizationId organizationId,
        ProjectFilter filter,
        PageRequest page,
        CancellationToken ct
    )
    {
        var query = session
            .Query<ProjectProjection>()
            .Where(p => p.OrganizationId == organizationId.Value);
        if (filter.Status is { } status)
            query = query.Where(p => p.Status == status);
        if (filter.ManagerId is { } managerId)
            query = query.Where(p => p.Manager!.Id == managerId);

        // Not by the id: it is the opportunity's, so it tells when the sale began, not when it was won.
        var rows = await query
            .OrderByDescending(p => p.PlannedAt)
            .ThenByDescending(p => p.Id)
            .Skip(page.Skip)
            .Take(page.Take)
            .ToListAsync(ct);

        return page.ToSlice<ProjectListItem>([
            .. rows.Select(p => new ProjectListItem(
                p.Id,
                p.Name,
                p.Client,
                p.Manager,
                p.Status,
                p.PricingModel,
                p.BudgetHours,
                p.UsedHours,
                BudgetUse.Percent(p.UsedHours, p.BudgetHours),
                p.Currency,
                p.Value,
                p.PlannedStart,
                p.PlannedAt
            )),
        ]);
    }

    public async Task<ProjectDetails?> GetAsync(
        Guid projectId,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var details = await session.Events.AggregateStreamAsync<ProjectDetails>(
            projectId,
            token: ct
        );
        return details?.OrganizationId == organizationId.Value ? details : null;
    }
}
