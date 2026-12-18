using SoftHouse.Operations.Api.Endpoints.People.Maps;

namespace SoftHouse.Operations.Api.Endpoints.People;

internal static class Endpoint
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(ApiEndpoints.People).WithTags("People");

        MapList.Map(group);
    }
}
