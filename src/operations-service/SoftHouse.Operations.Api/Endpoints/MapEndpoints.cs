namespace SoftHouse.Operations.Api.Endpoints;

public static class MapEndpoints
{
    public static void MapOperationsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        Projects.Endpoint.Map(endpoints);
        People.Endpoint.Map(endpoints);
        Timesheets.Endpoint.Map(endpoints);
        Reports.Endpoint.Map(endpoints);
    }
}
