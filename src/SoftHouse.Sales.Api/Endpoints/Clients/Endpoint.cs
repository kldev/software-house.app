using SoftHouse.Sales.Api.Endpoints.Clients.Maps;

namespace SoftHouse.Sales.Api.Endpoints.Clients;

internal static class Endpoint
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(ApiEndpoints.Clients).WithTags("Clients");

        MapRegister.Map(group);
        MapList.Map(group);
    }
}
