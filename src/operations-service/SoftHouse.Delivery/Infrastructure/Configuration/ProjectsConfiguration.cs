using JasperFx.Events.Projections;
using Marten;
using Marten.EntityFrameworkCore;
using SoftHouse.Delivery.Events;
using SoftHouse.Delivery.Projections;

namespace SoftHouse.Delivery.Infrastructure.Configuration;

/// <summary>What projects put in the store. Every index starts with the organization.</summary>
internal static class ProjectsConfiguration
{
    public static void Configure(StoreOptions options)
    {
        options.Events.AddEventType<ProjectPlanned>();
        options.Events.AddEventType<ProjectManagerAssigned>();
        options.Events.AddEventType<ProjectStarted>();
        options.Events.AddEventType<ProjectPutOnHold>();
        options.Events.AddEventType<ProjectResumed>();
        options.Events.AddEventType<ProjectClosed>();
        options.Events.AddEventType<ProjectCancelled>();
        options.Events.AddEventType<TeamMemberAdded>();
        options.Events.AddEventType<TeamMemberRemoved>();
        options.Events.AddEventType<MilestoneAdded>();
        options.Events.AddEventType<MilestoneReached>();
        options.Events.AddEventType<MilestoneRemoved>();
        options.Events.AddEventType<HoursBooked>();
        options.Events.AddEventType<BudgetThresholdReached>();

        options.Projections.Snapshot<ProjectProjection>(SnapshotLifecycle.Async);
        // One per filter of the list.
        options
            .Schema.For<ProjectProjection>()
            .DatabaseSchemaName(DeliveryModule.Schema)
            .Index(p => new { p.OrganizationId, p.Status })
            .Index(
                p => new { p.OrganizationId, p.Manager!.Id },
                index => index.Name = "idx_project_manager"
            );

        options.Projections.Snapshot<ProjectMembers>(SnapshotLifecycle.Async);
        options
            .Schema.For<ProjectMembers>()
            .DatabaseSchemaName(DeliveryModule.Schema)
            .Index(p => p.OrganizationId);

        options.Add(new ProjectBudgetProjection(), ProjectionLifecycle.Async);
    }
}
