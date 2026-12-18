using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Documents;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Projections;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Infrastructure.Query;

internal sealed class ClientQueries(IQuerySession session) : IClientQueries
{
    private const int SuggestionCount = 25;

    /// <summary>Documents hold the number of an industry, people read its name. Made of the enum only, so safe as SQL.</summary>
    private static readonly string IndustryPosition =
        $"array_position(array[{string.Join(",", Enum.GetValues<Industry>().OrderBy(industry => industry.ToString(), StringComparer.Ordinal).Select(industry => (int)industry))}], (d.data ->> 'Industry')::int)";

    public async Task<Slice<ClientListItem>> ListAsync(
        OrganizationId organizationId,
        ClientFilter filter,
        ClientOrder order,
        PageRequest page,
        CancellationToken ct
    )
    {
        var query = OfOrganization(organizationId);
        if (SearchText.Normalize(filter.Search) is { } text)
            query = Matching(query, text);
        if (filter.Industry is { } industry)
            query = query.Where(c => c.Industry == industry);

        var rows = await Ordered(query, order).Skip(page.Skip).Take(page.Take).ToListAsync(ct);

        return page.ToSlice<ClientListItem>([
            .. rows.Select(c => new ClientListItem(
                c.Id,
                c.Name,
                c.TaxId,
                c.Industry,
                c.RegisteredAt
            )),
        ]);
    }

    public async Task<Slice<ClientSuggestion>> SuggestAsync(
        OrganizationId organizationId,
        string? search,
        CancellationToken ct
    )
    {
        var page = new PageRequest(size: SuggestionCount);
        var clients = OfOrganization(organizationId);
        if (SearchText.Normalize(search) is not { } text)
        {
            // The ids are time-ordered (ClientId.New), so this is newest first.
            var newest = await clients.OrderByDescending(c => c.Id).Take(page.Take).ToListAsync(ct);
            return page.ToSlice<ClientSuggestion>([.. newest.Select(Suggestion)]);
        }

        var starting = await clients
            .Where(c => c.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Take(page.Take)
            .ToListAsync(ct);
        if (starting.Count == page.Take)
            return page.ToSlice<ClientSuggestion>([.. starting.Select(Suggestion)]);

        var matching = await Matching(clients, text)
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Take(page.Take)
            .ToListAsync(ct);
        return page.ToSlice<ClientSuggestion>([
            .. starting.Concat(matching).DistinctBy(c => c.Id).Select(Suggestion),
        ]);
    }

    public async Task<ClientDetails?> GetAsync(
        Guid clientId,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var client = await session.Events.AggregateStreamAsync<ClientProjection>(
            clientId,
            token: ct
        );
        if (client?.OrganizationId != organizationId.Value)
            return null;

        var contacts = await session
            .Query<ClientContact>()
            .Where(c => c.OrganizationId == organizationId.Value && c.ClientId == clientId)
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .ToListAsync(ct);
        return new ClientDetails(
            client.Id,
            client.Name,
            client.TaxId,
            client.Industry,
            client.RegisteredAt,
            [.. contacts.Select(c => new ContactPerson(c.Id, c.Name, c.Email, c.Phone))]
        );
    }

    private IQueryable<ClientProjection> OfOrganization(OrganizationId organizationId) =>
        session.Query<ClientProjection>().Where(c => c.OrganizationId == organizationId.Value);

    /// <summary>The id comes last, so a page never repeats or skips a client.</summary>
    private static IQueryable<ClientProjection> Ordered(
        IQueryable<ClientProjection> clients,
        ClientOrder order
    ) =>
        order switch
        {
            { By: ClientSort.Industry } => clients.OrderBySql(
                $"{IndustryPosition} {(order.Descending ? "desc" : "asc")} nulls last, d.data ->> 'Name', d.id"
            ),
            { By: ClientSort.Since, Descending: true } => clients
                .OrderByDescending(c => c.RegisteredAt)
                .ThenBy(c => c.Name)
                .ThenBy(c => c.Id),
            { By: ClientSort.Since } => clients
                .OrderBy(c => c.RegisteredAt)
                .ThenBy(c => c.Name)
                .ThenBy(c => c.Id),
            { Descending: true } => clients.OrderByDescending(c => c.Name).ThenBy(c => c.Id),
            _ => clients.OrderBy(c => c.Name).ThenBy(c => c.Id),
        };

    private static IQueryable<ClientProjection> Matching(
        IQueryable<ClientProjection> clients,
        string text
    )
    {
        var taxId = TaxId.WithoutSeparators(text);
        // "-" alone is a text to look for in names, but nothing of a tax ID.
        return taxId.Length == 0
            ? clients.Where(c => c.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
            : clients.Where(c =>
                c.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                || c.TaxId!.Contains(taxId, StringComparison.OrdinalIgnoreCase)
            );
    }

    private static ClientSuggestion Suggestion(ClientProjection client) =>
        new(client.Id, client.Name, client.TaxId);
}
