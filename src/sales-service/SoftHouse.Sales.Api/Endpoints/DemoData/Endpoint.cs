using SoftHouse.Sales.Api.Endpoints.DemoData.Maps;

namespace SoftHouse.Sales.Api.Endpoints.DemoData;

internal static class Endpoint
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(ApiEndpoints.DemoData).WithTags("Demo data");

        MapSeed.Map(group);
    }
}
