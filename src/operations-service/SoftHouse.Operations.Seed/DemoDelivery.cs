using Marten;
using SoftHouse.Delivery.Application.AddMilestone;
using SoftHouse.Delivery.Application.AddTeamMember;
using SoftHouse.Delivery.Application.AssignProjectManager;
using SoftHouse.Delivery.Application.CloseProject;
using SoftHouse.Delivery.Application.HoldProject;
using SoftHouse.Delivery.Application.ReachMilestone;
using SoftHouse.Delivery.Application.StartProject;
using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.Delivery.Projections;
using SoftHouse.Seed;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;
using Wolverine;

namespace SoftHouse.Operations.Seed;

/// <summary>The projects from the point of view of their manager.</summary>
internal sealed class DemoDelivery(
    IMessageBus bus,
    IQuerySession session,
    DemoSalesWon story,
    UserRef manager,
    CancellationToken ct
)
{
    // In days after the sale.
    private const int StartDay = 3;
    private const int HoldDay = 30;
    private const int CloseDay = 120;

    /// <summary>Who does what; on a project they get the part of it that was sold.</summary>
    private static readonly (Guid Person, WorkType[] Work)[] Crew =
    [
        (DemoPeople.Dev, [WorkType.Development, WorkType.DevOps, WorkType.Support]),
        (DemoPeople.Tess, [WorkType.Analysis, WorkType.Design, WorkType.Testing]),
        (DemoPeople.Pat, [WorkType.ProjectManagement]),
    ];

    private IEnumerable<DemoSale> Delivered =>
        story.Sales.Where(sale => sale.Course != DeliveryCourse.Waiting);

    /// <summary>The days somebody works on the project, up to yesterday.</summary>
    public static (DateOnly First, DateOnly Last) WorkingPeriod(
        DemoSale sale,
        DateTimeOffset toldAt
    )
    {
        var won = DateOnly.FromDateTime(sale.WonAt.UtcDateTime);
        return (
            won.AddDays(StartDay),
            sale.Course switch
            {
                DeliveryCourse.Finished => won.AddDays(CloseDay - 1),
                DeliveryCourse.OnHold => won.AddDays(HoldDay - 1),
                _ => DateOnly.FromDateTime(toldAt.UtcDateTime).AddDays(-1),
            }
        );
    }

    /// <summary>A manager, a team and the start of every project that is under way.</summary>
    public async Task StartAsync()
    {
        foreach (var sale in Delivered)
        {
            var project = await ProjectAsync(sale);
            if (project.Manager is null)
                await AfterAsync<ProjectManagerAssigned>(
                    sale,
                    1,
                    new AssignProjectManager(project.Id, story.OrganizationId, manager.Id, manager)
                );

            var (firstDay, _) = WorkingPeriod(sale, story.ToldAt);
            foreach (var (person, work) in Crew)
            {
                var sold = work.Intersect(project.Budget.Select(line => line.WorkType)).ToList();
                if (sold.Count > 0 && project.Team.All(member => member.Person.Id != person))
                    await AfterAsync<TeamMemberAdded>(
                        sale,
                        2,
                        new AddTeamMember(
                            project.Id,
                            story.OrganizationId,
                            person,
                            sold,
                            firstDay,
                            null,
                            manager
                        )
                    );
            }

            foreach (var (name, dueDay, _) in PlanOf(sale))
                if (project.Milestones.All(milestone => milestone.Name != name))
                    await AfterAsync<MilestoneAdded>(
                        sale,
                        2,
                        new AddMilestone(
                            project.Id,
                            story.OrganizationId,
                            name,
                            DateOnly.FromDateTime(sale.WonAt.UtcDateTime).AddDays(dueDay),
                            manager
                        )
                    );

            if (project.Status == ProjectStatus.Planned)
                await AfterAsync<ProjectStarted>(
                    sale,
                    StartDay,
                    new StartProject(project.Id, story.OrganizationId, manager)
                );
        }
    }

    /// <summary>What has been stopped or closed by today.</summary>
    public async Task FinishAsync()
    {
        foreach (var sale in Delivered)
        {
            var project = await ProjectAsync(sale);
            var status = project.Status;
            foreach (var (name, _, reachedDay) in PlanOf(sale))
                if (
                    reachedDay is { } day
                    && project.Milestones.First(milestone => milestone.Name == name)
                        is { ReachedAt: null } open
                )
                    await AfterAsync<MilestoneReached>(
                        sale,
                        day,
                        new ReachMilestone(project.Id, story.OrganizationId, open.Id, manager)
                    );

            if (sale.Course == DeliveryCourse.OnHold && status == ProjectStatus.Active)
                await AfterAsync<ProjectPutOnHold>(
                    sale,
                    HoldDay,
                    new HoldProject(
                        sale.OpportunityId,
                        story.OrganizationId,
                        "The client is changing its warehouse system first",
                        manager
                    )
                );
            if (sale.Course == DeliveryCourse.Finished && status != ProjectStatus.Closed)
                await AfterAsync<ProjectClosed>(
                    sale,
                    CloseDay,
                    new CloseProject(sale.OpportunityId, story.OrganizationId, manager)
                );
        }
    }

    /// <summary>The milestones of a project: the day each is due and the day it was reached, if it was.</summary>
    private static (string Name, int DueDay, int? ReachedDay)[] PlanOf(DemoSale sale) =>
        sale.Course switch
        {
            DeliveryCourse.Finished => [("First version", 45, 47), ("Handover", 118, 117)],
            // The second one is a week late today: the sale was 98 days ago.
            DeliveryCourse.Running =>
            [
                ("First version", 40, 43),
                ("Test with real customers", 91, null),
                ("Launch", 130, null),
            ],
            DeliveryCourse.OnHold => [("Clickable design", 25, 27), ("First release", 90, null)],
            _ => [],
        };

    private async Task<ProjectDetails> ProjectAsync(DemoSale sale) =>
        await session.Events.AggregateStreamAsync<ProjectDetails>(sale.OpportunityId, token: ct)
        ?? throw new ProjectNotPlannedYetException(sale.OpportunityId);

    private async Task AfterAsync<TEvent>(DemoSale sale, int days, object command)
    {
        using (SeedClock.At(sale.WonAt.AddDays(days)))
            await bus.InvokeAsync<TEvent>(command, ct);
    }
}
