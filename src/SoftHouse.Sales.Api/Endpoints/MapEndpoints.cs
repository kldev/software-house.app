namespace SoftHouse.Sales.Api.Endpoints;

public static class MapEndpoints
{
    public static void MapSalesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        Clients.Endpoint.Map(endpoints);
        Opportunities.Endpoint.Map(endpoints);
    }
}
