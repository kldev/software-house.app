using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.ChooseOpportunityContact;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapChooseContact
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{opportunityId:guid}/contact", Handler)
            .WithName("ChooseOpportunityContact")
            .WithSummary("Choose whom to talk to at the client")
            .WithDescription("Only while the opportunity is open.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<OpportunityContactChosen>();

    private static async Task<IResult> Handler(
        Guid opportunityId,
        AppUserAuthenticated caller,
        ChooseContactRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<OpportunityContactChosen>(
                new ChooseOpportunityContact(
                    opportunityId,
                    caller.OrganizationId.Value,
                    request.ContactId,
                    SalesActor.From(caller.User, caller.Roles)
                ),
                ct
            )
        );

    private sealed record ChooseContactRequest(
        [property: Description("A contact person of the opportunity's client; null for nobody.")]
            Guid? ContactId
    );
}
