using Marten;
using SoftHouse.Delivery.Application.AddTeamMember;
using SoftHouse.Delivery.Application.AssignProjectManager;
using SoftHouse.Delivery.Application.CloseProject;
using SoftHouse.Delivery.Application.HoldProject;
using SoftHouse.Delivery.Application.StartProject;
using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.Delivery.Projections;
using SoftHouse.Seed;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.Operations.Seed;

/// <summary>
/// Plays the project manager after a demo sale, with Delivery's own commands. Each command is a transaction of its own,
/// so the handler looks at how far the project is and does only what is missing: a repeated message continues.
/// </summary>
public static class DemoSaleWonHandler
{
    /// <summary>Who does what; on a project they get the part of it that was sold.</summary>
    private static readonly (Guid Person, WorkType[] Work)[] Crew =
    [
        (DemoPeople.Dev, [WorkType.Development, WorkType.DevOps, WorkType.Support]),
        (DemoPeople.Tess, [WorkType.Analysis, WorkType.Design, WorkType.Testing]),
        (DemoPeople.Pat, [WorkType.ProjectManagement]),
    ];

    /// <summary>The project comes with another message, from another queue: wait for it a little.</summary>
    public static void Configure(HandlerChain chain) =>
        chain
            .OnException<ProjectNotPlannedYetException>()
            .RetryWithCooldown(
                TimeSpan.FromMilliseconds(100),
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromSeconds(2),
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(10)
            );

    public static async Task HandleAsync(
        DemoSaleWon message,
        IMessageBus bus,
        IQuerySession session,
        IUserSnapshotRepository users,
        CancellationToken ct
    )
    {
        var (id, organizationId) = (message.OpportunityId, message.OrganizationId);
        var project = await session.Events.AggregateStreamAsync<ProjectDetails>(id, token: ct)
            ?? throw new ProjectNotPlannedYetException(id);
        if (message.Course == DeliveryCourse.Waiting)
            return;

        var manager = (
            await OrganizationAccess.UserAsync(
                users,
                DemoPeople.Pat,
                OrganizationId.From(organizationId),
                ct
            )
        ).ToRef();

        if (project.Manager is null)
            await AfterAsync<ProjectManagerAssigned>(
                1,
                new AssignProjectManager(id, organizationId, manager.Id, manager)
            );

        var firstDay = DateOnly.FromDateTime(message.WonAt.UtcDateTime).AddDays(3);
        foreach (var (person, work) in Crew)
        {
            var sold = work.Intersect(project.Budget.Select(line => line.WorkType)).ToList();
            if (sold.Count > 0 && project.Team.All(member => member.Person.Id != person))
                await AfterAsync<TeamMemberAdded>(
                    2,
                    new AddTeamMember(id, organizationId, person, sold, firstDay, null, manager)
                );
        }

        if (project.Status == ProjectStatus.Planned)
            await AfterAsync<ProjectStarted>(3, new StartProject(id, organizationId, manager));

        if (
            message.Course == DeliveryCourse.OnHold
            && project.Status is ProjectStatus.Planned or ProjectStatus.Active
        )
            await AfterAsync<ProjectPutOnHold>(
                30,
                new HoldProject(
                    id,
                    organizationId,
                    "The client is changing its warehouse system first",
                    manager
                )
            );
        if (message.Course == DeliveryCourse.Finished && project.Status != ProjectStatus.Closed)
            await AfterAsync<ProjectClosed>(120, new CloseProject(id, organizationId, manager));
        return;

        async Task AfterAsync<TEvent>(int days, object command)
        {
            using (SeedClock.At(message.WonAt.AddDays(days)))
                await bus.InvokeAsync<TEvent>(command, ct);
        }
    }
}

/// <summary>The real message about this sale has not been handled yet.</summary>
public sealed class ProjectNotPlannedYetException(Guid projectId)
    : Exception($"Project {projectId} is not planned yet.");
