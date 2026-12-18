using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.RemoveTeamMember;

public static class RemoveTeamMemberHandler
{
    public const string FromRequiredMessage =
        "The first day without this person on the team is required.";
    public const string NotOnTeamMessage = "This person is not on the team from that day on.";

    [AggregateHandler]
    public static (TeamMemberRemoved, Wolverine.Marten.Events) Handle(
        RemoveTeamMember command,
        Project? project,
        IClock clock
    )
    {
        var found = DeliveryAccess.ProjectOfManager(
            project,
            command.ProjectId,
            command.OrganizationId,
            command.RemovedBy
        );
        if (command.From is not { } from)
            throw new ValidationException(FromRequiredMessage);
        if (!found.Team.Any(m => m.Person.Id == command.UserId && m.Overlaps(from, null)))
            throw new BusinessRuleException(NotOnTeamMessage);

        var @event = new TeamMemberRemoved(
            found.Id,
            command.OrganizationId,
            command.UserId,
            from,
            command.RemovedBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
