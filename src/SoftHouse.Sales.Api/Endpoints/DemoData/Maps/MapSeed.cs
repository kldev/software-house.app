using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Seed;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.Sales.Api.Endpoints.DemoData.Maps;

internal static class MapSeed
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("", Handler)
            .WithName("SeedDemoData")
            .WithSummary("Fill the demo organization with half a year of sales and projects")
            .WithDescription(
                "Once per database. The projects appear a moment later, when Operations has played its part."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<SalesSeeded>();

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        SalesSeeder seeder,
        CancellationToken ct
    ) => TypedResults.Ok(await seeder.SeedAsync(caller.OrganizationId, ct));
}
