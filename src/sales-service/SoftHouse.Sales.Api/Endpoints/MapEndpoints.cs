namespace SoftHouse.Sales.Api.Endpoints;

public static class MapEndpoints
{
    public static void MapSalesEndpoints(this IEndpointRouteBuilder endpoints, bool seedEnabled)
    {
        Clients.Endpoint.Map(endpoints);
        Opportunities.Endpoint.Map(endpoints);
        Reports.Endpoint.Map(endpoints);
        if (seedEnabled)
            DemoData.Endpoint.Map(endpoints);
    }
}
