using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Application;

/// <summary>What several handlers of Sales ask before they change anything. It reads and refuses, never writes.</summary>
public static class SalesAccess
{
    public const string NotYoursMessage =
        "Only the salesperson of this opportunity or a sales manager can change it.";

    /// <summary>The client named in a request, as it is called now.</summary>
    /// <exception cref="NotFoundException">There is no such client in this organization.</exception>
    public static async Task<ClientRef> ClientAsync(
        IClientSnapshots clients,
        Guid clientId,
        OrganizationId organizationId,
        CancellationToken ct
    ) =>
        await clients.GetClientAsync(clientId, organizationId, ct)
        ?? throw new NotFoundException("Client", clientId);

    /// <exception cref="ForbiddenException">It is led by somebody else and the caller is not a manager.</exception>
    public static void RequireMayChange(Opportunity opportunity, SalesActor actor)
    {
        if (!actor.IsManager && opportunity.SalespersonId != actor.User.Id)
            throw new ForbiddenException(NotYoursMessage);
    }
}
