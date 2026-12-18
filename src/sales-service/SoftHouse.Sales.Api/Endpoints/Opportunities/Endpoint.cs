using SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities;

internal static class Endpoint
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(ApiEndpoints.Opportunities).WithTags("Opportunities");

        MapOpen.Map(group);
        MapList.Map(group);
        MapGet.Map(group);
        MapChooseContact.Map(group);
        MapChangeStage.Map(group);
        MapDraftOffer.Map(group);
        MapAcceptOffer.Map(group);
        MapWin.Map(group);
        MapLose.Map(group);
        MapScheduleFollowUp.Map(group);
        MapCompleteFollowUp.Map(group);
    }
}
