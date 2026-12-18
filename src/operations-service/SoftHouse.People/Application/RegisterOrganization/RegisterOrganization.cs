namespace SoftHouse.People.Application.RegisterOrganization;

/// <param name="OrganizationId">Chosen by the caller, because the accounts at the identity provider carry it too.</param>
public sealed record RegisterOrganization(Guid OrganizationId, string? Name);
