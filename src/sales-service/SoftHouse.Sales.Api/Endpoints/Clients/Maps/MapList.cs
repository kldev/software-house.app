using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Paging;

namespace SoftHouse.Sales.Api.Endpoints.Clients.Maps;

internal static class MapList
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("", Handler)
            .WithName("ListClients")
            .WithSummary("List the organization's clients by name")
            .WithDescription("A client registered a moment ago may appear with a short delay.")
            .ProducesStandardErrors()
            .Produces<Slice<ClientListItem>>();

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        IClientQueries clients,
        CancellationToken ct,
        [Description("A part of the name or of the tax ID, in any letter case.")]
            string? search = null,
        [Description("Only in this line of business.")] Industry? industry = null,
        [Description("From 1.")] int page = 1,
        [Description("Rows per page, up to 200.")] int size = PageRequest.DefaultSize
    ) =>
        TypedResults.Ok(
            await clients.ListAsync(
                caller.OrganizationId,
                new ClientFilter(search, industry),
                new PageRequest(page, size),
                ct
            )
        );
}
