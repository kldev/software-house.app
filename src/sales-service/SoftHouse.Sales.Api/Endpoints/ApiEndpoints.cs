namespace SoftHouse.Sales.Api.Endpoints;

/// <summary>Every route of this host. The gateway forwards <c>/api/sales/**</c> here unchanged.</summary>
internal static class ApiEndpoints
{
    private const string Base = "/api/sales";

    public const string Clients = $"{Base}/clients";

    public const string Opportunities = $"{Base}/opportunities";

    public const string Reports = $"{Base}/reports";

    public const string DemoData = $"{Base}/demo-data";
}
