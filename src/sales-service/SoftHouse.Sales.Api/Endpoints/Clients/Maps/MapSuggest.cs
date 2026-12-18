using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application.Port;
using SoftHouse.SharedKernel.Paging;

namespace SoftHouse.Sales.Api.Endpoints.Clients.Maps;

internal static class MapSuggest
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("/suggestions", Handler)
            .WithName("SuggestClients")
            .WithSummary("Suggest up to 25 clients to choose from")
            .WithDescription(
                "The newest clients, or the ones that match the text: names that start with it first. "
                    + "hasMore means that a longer text would narrow them down. "
                    + "A client registered a moment ago may appear with a short delay."
            )
            .ProducesStandardErrors()
            .Produces<Slice<ClientSuggestion>>();

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        IClientQueries clients,
        CancellationToken ct,
        [Description("A part of the name or of the tax ID, in any letter case.")]
            string? search = null
    ) => TypedResults.Ok(await clients.SuggestAsync(caller.OrganizationId, search, ct));
}
