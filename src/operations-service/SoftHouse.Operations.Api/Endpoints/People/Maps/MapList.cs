using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Operations.Api.Endpoints.People.Maps;

internal static class MapList
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("", Handler)
            .WithName("ListPeople")
            .WithSummary("The people of the organization, by name")
            .WithDescription(
                "For a project manager to choose a team or the next manager from, and for an administrator."
            )
            .RequireAuthorization(policy =>
                policy.RequireRole(Roles.ProjectManager, Roles.OrganizationAdmin)
            )
            .ProducesStandardErrors()
            .Produces<IReadOnlyList<OrganizationMember>>();

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        IUserSnapshotRepository users,
        CancellationToken ct
    )
    {
        var found = await users.ListUsersAsync(caller.OrganizationId, ct);
        return TypedResults.Ok<IReadOnlyList<OrganizationMember>>([
            .. found.Select(user => new OrganizationMember(user.Id, user.DisplayName, user.Roles)),
        ]);
    }

    /// <summary>Without the e-mail address: nobody needs it to choose a person.</summary>
    // ReSharper disable NotAccessedPositionalProperty.Local - read by the JSON serializer
    private sealed record OrganizationMember(
        Guid Id,
        string DisplayName,
        IReadOnlyList<string> Roles
    );
}
