using SoftHouse.Operations.Api.Endpoints.Projects.Maps;

namespace SoftHouse.Operations.Api.Endpoints.Projects;

internal static class Endpoint
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(ApiEndpoints.Projects).WithTags("Projects");

        MapList.Map(group);
        MapGet.Map(group);
        MapAssignManager.Map(group);
        MapStart.Map(group);
        MapCancel.Map(group);
        MapHold.Map(group);
        MapResume.Map(group);
        MapClose.Map(group);
        MapAddTeamMember.Map(group);
        MapRemoveTeamMember.Map(group);
        MapAddMilestone.Map(group);
        MapReachMilestone.Map(group);
        MapRemoveMilestone.Map(group);
    }
}
