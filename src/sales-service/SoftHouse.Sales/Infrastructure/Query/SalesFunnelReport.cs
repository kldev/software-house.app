using Microsoft.EntityFrameworkCore;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Reports.ReadModel;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Infrastructure.Query;

internal sealed class SalesFunnelReport(SalesFunnelDbContext reports) : ISalesFunnelReport
{
    public async Task<SalesFunnel> ReadAsync(
        OrganizationId organizationId,
        DateTimeOffset? openedFrom,
        CancellationToken ct
    )
    {
        var query = reports
            .Opportunities.AsNoTracking()
            .Where(o => o.OrganizationId == organizationId.Value);
        // PostgreSQL's driver takes UTC only.
        if (openedFrom?.ToUniversalTime() is { } from)
            query = query.Where(o => o.OpenedAt >= from);

        var groups = await query
            .GroupBy(o => new
            {
                o.Stage,
                o.FurthestStage,
                o.Currency,
            })
            .Select(group => new
            {
                group.Key,
                Count = group.Count(),
                Value = group.Sum(o => o.Value),
            })
            .ToListAsync(ct);

        return SalesFunnel.From([
            .. groups.Select(group => new SalesFunnelGroup(
                Enum.Parse<OpportunityStage>(group.Key.Stage),
                Enum.Parse<OpportunityStage>(group.Key.FurthestStage),
                Enum.Parse<Currency>(group.Key.Currency),
                group.Count,
                group.Value
            )),
        ]);
    }
}
