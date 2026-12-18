using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Application.Port;

public interface IClientQueries
{
    /// <summary>The organization's clients in the given order. A client registered a moment ago may not be there yet.</summary>
    Task<Slice<ClientListItem>> ListAsync(
        OrganizationId organizationId,
        ClientFilter filter,
        ClientOrder order,
        PageRequest page,
        CancellationToken ct
    );

    /// <summary>
    /// A few clients to choose from: the newest, or the ones that match the text. Names that start with it come first,
    /// so a client can always be found by its whole name, however many others contain it.
    /// </summary>
    Task<Slice<ClientSuggestion>> SuggestAsync(
        OrganizationId organizationId,
        string? search,
        CancellationToken ct
    );

    /// <summary>The client as of its last event, or null when it is not this organization's.</summary>
    Task<ClientDetails?> GetAsync(
        Guid clientId,
        OrganizationId organizationId,
        CancellationToken ct
    );
}

/// <summary>Every condition given must hold; null means "any".</summary>
/// <param name="Search">A part of the name or of the tax ID, as somebody typed it.</param>
public sealed record ClientFilter(string? Search, Industry? Industry);

/// <summary>Clients alike in it are ordered by name, always from A.</summary>
public sealed record ClientOrder(ClientSort By, bool Descending);

public enum ClientSort
{
    Name,

    /// <summary>By what it is called. A client without one comes last, in both directions.</summary>
    Industry,

    /// <summary>By the day of registration.</summary>
    Since,
}

public sealed record ClientSuggestion(Guid Id, string Name, string? TaxId);

public sealed record ClientListItem(
    Guid Id,
    string Name,
    string? TaxId,
    Industry? Industry,
    DateTimeOffset RegisteredAt
);
