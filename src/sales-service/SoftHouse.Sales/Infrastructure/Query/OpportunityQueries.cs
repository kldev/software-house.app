using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Projections;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Infrastructure.Query;

internal sealed class OpportunityQueries(IQuerySession session) : IOpportunityQueries
{
    public async Task<Slice<OpportunityListItem>> ListAsync(
        OrganizationId organizationId,
        OpportunityFilter filter,
        PageRequest page,
        CancellationToken ct
    )
    {
        var query = session
            .Query<OpportunityProjection>()
            .Where(o => o.OrganizationId == organizationId.Value);
        if (SearchText.Normalize(filter.Search) is { } text)
            query = query.Where(o =>
                o.Title.Contains(text, StringComparison.OrdinalIgnoreCase)
                || o.Client.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
            );
        if (filter.Stage is { } stage)
            query = query.Where(o => o.Stage == stage);
        if (filter.SalespersonId is { } salespersonId)
            query = query.Where(o => o.Salesperson.Id == salespersonId);
        if (filter.ClientId is { } clientId)
            query = query.Where(o => o.Client.Id == clientId);

        // The ids are time-ordered (OpportunityId.New), so this is newest first.
        var rows = await query
            .OrderByDescending(o => o.Id)
            .Skip(page.Skip)
            .Take(page.Take)
            .ToListAsync(ct);

        return page.ToSlice<OpportunityListItem>([
            .. rows.Select(o => new OpportunityListItem(
                o.Id,
                o.Title,
                o.Client,
                o.Salesperson,
                o.ServiceKind,
                o.Stage,
                o.EstimatedValue,
                o.Currency,
                o.PlannedStart,
                o.OpenedAt
            )),
        ]);
    }

    public async Task<OpportunityDetails?> GetAsync(
        Guid opportunityId,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var details = await session.Events.AggregateStreamAsync<OpportunityDetails>(
            opportunityId,
            token: ct
        );
        return details?.OrganizationId == organizationId.Value ? details : null;
    }
}
