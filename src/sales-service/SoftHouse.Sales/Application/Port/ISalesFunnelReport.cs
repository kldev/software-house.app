using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Application.Port;

public interface ISalesFunnelReport
{
    /// <summary>
    /// The organization's opportunities opened at that moment or later; null means all of them. A change made a moment
    /// ago may not be there yet.
    /// </summary>
    Task<SalesFunnel> ReadAsync(
        OrganizationId organizationId,
        DateTimeOffset? openedFrom,
        CancellationToken ct
    );
}
