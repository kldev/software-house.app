namespace SoftHouse.SharedKernel.Tenant;

/// <summary>An aggregate that belongs to one organization; another organization never learns it exists.</summary>
public interface IOrganizationDomain
{
    OrganizationId OrganizationId { get; }
}
