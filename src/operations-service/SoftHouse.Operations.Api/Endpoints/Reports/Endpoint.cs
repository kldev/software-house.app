using SoftHouse.Operations.Api.Endpoints.Reports.Maps;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.Operations.Api.Endpoints.Reports;

internal static class Endpoint
{
    /// <summary>Reports put everybody's money side by side, so they are for the managers only.</summary>
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(ApiEndpoints.Reports)
            .WithTags("Reports")
            .RequireAuthorization(policy =>
                policy.RequireRole(Roles.ProjectManager, Roles.SalesManager)
            );

        MapProjectBudget.Map(group);
        MapPersonHours.Map(group);
    }
}
