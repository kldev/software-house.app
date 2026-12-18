using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Projections;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Application.Port;

public interface IProjectQueries
{
    /// <summary>The organization's projects, the last sold first. A change made a moment ago may not be there yet.</summary>
    Task<Slice<ProjectListItem>> ListAsync(
        OrganizationId organizationId,
        ProjectFilter filter,
        PageRequest page,
        CancellationToken ct
    );

    /// <summary>The project as of its last event, or null when it is not this organization's.</summary>
    Task<ProjectDetails?> GetAsync(
        Guid projectId,
        OrganizationId organizationId,
        CancellationToken ct
    );
}

/// <summary>Every condition given must hold; null means "any".</summary>
public sealed record ProjectFilter(ProjectStatus? Status, Guid? ManagerId);

/// <param name="Manager">Null until somebody is assigned.</param>
public sealed record ProjectListItem(
    Guid Id,
    string Name,
    ClientRef Client,
    UserRef? Manager,
    ProjectStatus Status,
    PricingModel PricingModel,
    decimal BudgetHours,
    Currency Currency,
    decimal Value,
    DateOnly? PlannedStart,
    DateTimeOffset PlannedAt
);
