using SoftHouse.Sales.Domain;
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
}

/// <summary>Every condition given must hold; null means "any".</summary>
public sealed record OpportunityFilter(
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
    string Currency,
    DateOnly? PlannedStart,
    DateTimeOffset OpenedAt
);
