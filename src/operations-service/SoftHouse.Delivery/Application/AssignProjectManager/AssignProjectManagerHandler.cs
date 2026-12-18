using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using Wolverine.Marten;

namespace SoftHouse.Delivery.Application.AssignProjectManager;

public static class AssignProjectManagerHandler
{
    public const string RequiredMessage = "Manager is required.";
    public const string NotAManagerMessage = "This person does not have the project manager role.";
    public const string AlreadyAssignedMessage = "This person already manages the project.";

    /// <summary>
    /// Any project manager may do it, to take a project over too: one whose manager is gone would otherwise stay
    /// unchangeable for ever.
    /// </summary>
    [AggregateHandler]
    public static async Task<(ProjectManagerAssigned, Wolverine.Marten.Events)> HandleAsync(
        AssignProjectManager command,
        Project? project,
        IUserSnapshotRepository users,
        IClock clock,
        CancellationToken ct
    )
    {
        var found = DeliveryAccess.ProjectToChange(
            project,
            command.ProjectId,
            command.OrganizationId
        );
        var managerId = command.ManagerId.GetValueOrDefault();
        var errors = new Errors();
        errors.Require(command.ManagerId is not null, RequiredMessage, nameof(command.ManagerId));
        errors.ThrowIfAny();

        var manager = await OrganizationAccess.UserAsync(
            users,
            managerId,
            found.OrganizationId,
            ct
        );
        if (!manager.Roles.Contains(Roles.ProjectManager))
            throw new BusinessRuleException(NotAManagerMessage);
        if (found.ManagerId == managerId)
            throw new BusinessRuleException(AlreadyAssignedMessage);

        var @event = new ProjectManagerAssigned(
            found.Id,
            command.OrganizationId,
            manager.ToRef(),
            command.AssignedBy,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
