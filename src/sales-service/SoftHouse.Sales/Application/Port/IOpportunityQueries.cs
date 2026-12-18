using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Projections;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Application.Port;

public interface IOpportunityQueries
{
    /// <summary>The organization's opportunities, newest first. A change made a moment ago may not be there yet.</summary>
    Task<Slice<OpportunityListItem>> ListAsync(
        OrganizationId organizationId,
        OpportunityFilter filter,
        PageRequest page,
        CancellationToken ct
    );

    /// <summary>The opportunity as of its last event, or null when it is not this organization's.</summary>
    Task<OpportunityDetails?> GetAsync(
        Guid opportunityId,
        OrganizationId organizationId,
        CancellationToken ct
    );
}

/// <summary>Every condition given must hold; null means "any".</summary>
/// <param name="Search">A part of the title or of the client's name, as somebody typed it.</param>
public sealed record OpportunityFilter(
    string? Search,
    OpportunityStage? Stage,
    Guid? SalespersonId,
    Guid? ClientId
);

public sealed record OpportunityListItem(
    Guid Id,
    string Title,
    ClientRef Client,
    UserRef Salesperson,
    ServiceKind ServiceKind,
    OpportunityStage Stage,
    decimal EstimatedValue,
    Currency Currency,
    DateOnly? PlannedStart,
    DateTimeOffset OpenedAt
);
