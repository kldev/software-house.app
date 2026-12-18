using SoftHouse.Sales.Api.Endpoints.Clients.Maps;

namespace SoftHouse.Sales.Api.Endpoints.Clients;

internal static class Endpoint
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(ApiEndpoints.Clients).WithTags("Clients");

        MapRegister.Map(group);
        MapList.Map(group);
        MapSuggest.Map(group);
        MapGet.Map(group);
        MapAddContact.Map(group);
        MapChangeContact.Map(group);
        MapRemoveContact.Map(group);
    }
}
