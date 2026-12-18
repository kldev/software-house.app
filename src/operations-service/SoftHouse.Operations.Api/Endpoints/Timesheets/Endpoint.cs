using SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets;

/// <summary>
/// Everybody works on their own timesheet: whose it is comes from the token, never from the request. Only a project's
/// manager reaches somebody else's, by its id, and only the part on their project.
/// </summary>
internal static class Endpoint
{
    /// <summary>A month in a path: <c>/api/timesheets/2026/3</c>.</summary>
    public const string Month = "/{year:int:range(2000,2100)}/{month:int:range(1,12)}";

    /// <summary>One project's part of somebody's month.</summary>
    public const string ProjectPart = "/to-approve/{timesheetId:guid}/projects/{projectId:guid}";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(ApiEndpoints.Timesheets)
            .WithTags("Timesheets")
            .RequireAuthorization(policy =>
                policy.RequireRole(Roles.Developer, Roles.ProjectManager)
            );

        MapGetMonth.Map(group);
        MapListBookable.Map(group);
        MapLogTime.Map(group);
        MapChangeEntry.Map(group);
        MapRemoveEntry.Map(group);
        MapSubmit.Map(group);
        MapCorrect.Map(group);

        var approvals = group
            .MapGroup("")
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager));
        MapListToApprove.Map(approvals);
        MapGetProjectMonth.Map(approvals);
        MapApprove.Map(approvals);
        MapReject.Map(approvals);
    }
}
