using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.AddTeamMember;

public static class AddTeamMemberHandler
{
    public const string UserRequiredMessage = "Person is required.";
    public const string WorkTypesMessage = "At least one known work type is required, each once.";
    public const string FromRequiredMessage = "The first day is required.";
    public const string ToMessage = "The last day cannot be before the first one.";
    public const string OverlapMessage =
        "This person is already on the team in that time. Remove them from a day first, then add them again.";

    public static string NotInBudgetMessage(IEnumerable<WorkType> workTypes) =>
        $"The budget of this project has no {string.Join(", ", workTypes)}.";

    /// <summary>Also before the project starts: a team is put together first.</summary>
    [AggregateHandler]
    public static async Task<(TeamMemberAdded, Wolverine.Marten.Events)> HandleAsync(
        AddTeamMember command,
        Project? project,
        IUserSnapshotRepository users,
        IClock clock,
        CancellationToken ct
    )
    {
        var found = DeliveryAccess.ProjectOfManager(
            project,
            command.ProjectId,
            command.OrganizationId,
            command.AddedBy
        );
        var (userId, workTypes, from) = CheckValues(command);
        // Without a budget line the hours would have no rate and no limit.
        var notInBudget = workTypes.Except(found.BudgetedWork).ToList();
        if (notInBudget.Count > 0)
            throw new BusinessRuleException(NotInBudgetMessage(notInBudget));

        var person = await OrganizationAccess.UserAsync(users, userId, found.OrganizationId, ct);
        if (found.Team.Any(m => m.Person.Id == userId && m.Overlaps(from, command.To)))
            throw new BusinessRuleException(OverlapMessage);

        var @event = new TeamMemberAdded(
            found.Id,
            command.OrganizationId,
            person.ToRef(),
            workTypes,
            from,
            command.To,
            command.AddedBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }

    private static (Guid UserId, IReadOnlyList<WorkType> WorkTypes, DateOnly From) CheckValues(
        AddTeamMember command
    )
    {
        var userId = command.UserId.GetValueOrDefault();
        var workTypes = command.WorkTypes ?? [];
        var from = command.From.GetValueOrDefault();
        var errors = new Errors();
        errors.Require(userId != Guid.Empty, UserRequiredMessage, nameof(command.UserId));
        errors.Require(
            workTypes.Count > 0
                && workTypes.All(Enum.IsDefined)
                && workTypes.Distinct().Count() == workTypes.Count,
            WorkTypesMessage,
            nameof(command.WorkTypes)
        );
        errors.Require(command.From is not null, FromRequiredMessage, nameof(command.From));
        errors.Require(command.To is not { } to || to >= from, ToMessage, nameof(command.To));
        errors.ThrowIfAny();
        return (userId, workTypes, from);
    }
}
