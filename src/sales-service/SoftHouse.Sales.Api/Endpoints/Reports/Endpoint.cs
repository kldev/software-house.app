using SoftHouse.Sales.Api.Endpoints.Reports.Maps;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.Sales.Api.Endpoints.Reports;

internal static class Endpoint
{
    /// <summary>Reports put everybody's sales together, so they are for the managers only.</summary>
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(ApiEndpoints.Reports)
            .WithTags("Reports")
            .RequireAuthorization(policy => policy.RequireRole(Roles.SalesManager));

        MapSalesFunnel.Map(group);
    }
}
