using Marten;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Application;
using SoftHouse.Timesheets.Application.Port;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Projections;

namespace SoftHouse.Timesheets.Infrastructure.Query;

internal sealed class TimesheetQueries(IQuerySession session, IProjectSnapshotRepository projects)
    : ITimesheetQueries
{
    public async Task<TimesheetDetails> GetAsync(
        OrganizationId organizationId,
        UserRef person,
        DateOnly month,
        CancellationToken ct
    )
    {
        // The id is made of the organization and the person, so it can only be their own.
        var id = TimesheetId.For(organizationId.Value, person.Id, month);
        return await session.Events.AggregateStreamAsync<TimesheetDetails>(id, token: ct)
            ?? TimesheetDetails.Empty(id, organizationId.Value, person, month);
    }

    public async Task<IReadOnlyList<BookableProject>> ListBookableAsync(
        OrganizationId organizationId,
        Guid personId,
        DateOnly month,
        CancellationToken ct
    )
    {
        var lastDay = month.AddMonths(1).AddDays(-1);
        return
        [
            .. (await projects.GetProjectsOfMemberAsync(personId, organizationId, ct))
                .Where(TimeEntryRules.IsInProgress)
                .Select(project => new BookableProject(
                    project.ToRef(),
                    [
                        .. project
                            .Members.Where(member =>
                                member.UserId == personId
                                && member.From <= lastDay
                                && (member.To is null || month <= member.To)
                            )
                            .OrderBy(member => member.From)
                            .Select(member => new BookablePeriod(
                                member.WorkTypes,
                                member.From,
                                member.To
                            )),
                    ]
                ))
                .Where(project => project.Periods.Count > 0)
                .OrderBy(project => project.Project.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(project => project.Project.Id),
        ];
    }

    public async Task<Slice<TimesheetToApprove>> ListToApproveAsync(
        OrganizationId organizationId,
        Guid managerId,
        PageRequest page,
        CancellationToken ct
    )
    {
        var managed = (
            await projects.GetManagedProjectIdsAsync(managerId, organizationId, ct)
        ).ToArray();
        if (managed.Length == 0)
            return page.ToSlice<TimesheetToApprove>([]);

        var rows = await session
            .Query<SubmittedTimesheet>()
            .Where(t =>
                t.OrganizationId == organizationId.Value
                && t.WaitingProjectIds.Any(id => managed.Contains(id))
            )
            .OrderBy(t => t.SubmittedAt)
            .ThenBy(t => t.Id)
            .Skip(page.Skip)
            .Take(page.Take)
            .ToListAsync(ct);

        return page.ToSlice<TimesheetToApprove>([
            .. rows.Select(t => new TimesheetToApprove(
                t.Id,
                t.Person,
                t.Month,
                t.Submission,
                t.SubmittedAt.GetValueOrDefault(),
                [.. t.Waiting.Where(part => managed.Contains(part.Project.Id))]
            )),
        ]);
    }

    public async Task<ProjectMonth?> GetProjectMonthAsync(
        Guid timesheetId,
        Guid projectId,
        OrganizationId organizationId,
        Guid managerId,
        CancellationToken ct
    )
    {
        await ApprovalRules.CheckManagerAsync(projectId, organizationId, managerId, projects, ct);
        var timesheet = await session.Events.AggregateStreamAsync<TimesheetDetails>(
            timesheetId,
            token: ct
        );
        if (timesheet?.OrganizationId != organizationId.Value)
            return null;

        var approval = timesheet.Projects.FirstOrDefault(part => part.Project.Id == projectId);
        return approval is null
            ? null
            : new ProjectMonth(
                timesheet.Id,
                timesheet.Person,
                timesheet.Month,
                timesheet.Status,
                timesheet.Submission,
                approval,
                [.. timesheet.Entries.Where(entry => entry.Project.Id == projectId)],
                timesheet.Correction is { } correction
                    ? new ProjectCorrection(
                        correction.Reason,
                        correction
                            .Approved.Where(part => part.Project.Id == projectId)
                            .Sum(part => part.Hours)
                    )
                    : null
            );
    }
}
