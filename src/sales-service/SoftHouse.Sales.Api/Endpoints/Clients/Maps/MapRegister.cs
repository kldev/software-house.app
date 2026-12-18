using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application.RegisterClient;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Clients.Maps;

internal static class MapRegister
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("", Handler)
            .WithName("RegisterClient")
            .WithSummary("Register a client")
            .WithDescription(
                "The name and the tax ID are each unique in the organization; a duplicate is a 409."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<ClientRegistered>(StatusCodes.Status201Created);

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        RegisterClientRequest request,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var registered = await bus.InvokeAsync<ClientRegistered>(request.ToCommand(caller), ct);
        // No Location: there is no endpoint for a single client yet.
        return TypedResults.Created((string?)null, registered);
    }

    private sealed record RegisterClientRequest(
        [property: Description("The company's name, up to 200 characters.")] string? Name,
        [property: Description(
            "Tax or VAT number, 5 to 20 letters or digits; spaces, dots and dashes are ignored."
        )]
            string? TaxId = null,
        [property: Description("The client's line of business, when known.")]
            Industry? Industry = null
    )
    {
        public RegisterClient ToCommand(AppUserAuthenticated caller) =>
            new(caller.OrganizationId.Value, Name, TaxId, Industry, caller.User);
    }
}
