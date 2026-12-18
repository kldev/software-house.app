using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Domain;

/// <summary>
/// The delivery of one won opportunity, under the same id: one sale can never become two projects. Rebuilt from its
/// stream, never stored as a document.
/// </summary>
public sealed class Project : IOrganizationDomain
{
    private Project() { }

    public Guid Id { get; private set; }

    public OrganizationId OrganizationId { get; private set; }

    public ProjectStatus Status { get; private set; }

    public static Project Create(ProjectPlanned @event) =>
        new()
        {
            Id = @event.ProjectId,
            OrganizationId = OrganizationId.From(@event.OrganizationId),
            Status = ProjectStatus.Planned,
        };
}
