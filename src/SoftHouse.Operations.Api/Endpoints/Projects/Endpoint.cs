using SoftHouse.Operations.Api.Endpoints.Projects.Maps;

namespace SoftHouse.Operations.Api.Endpoints.Projects;

internal static class Endpoint
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(ApiEndpoints.Projects).WithTags("Projects");

        MapGet.Map(group);
    }
}
