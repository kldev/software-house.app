using Microsoft.EntityFrameworkCore;
using SoftHouse.Reports.ReadModel;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using SoftHouse.Timesheets.Application.Port;
using SoftHouse.Timesheets.Domain;

namespace SoftHouse.Timesheets.Infrastructure.Query;

internal sealed class PersonHoursReport(
    PersonMonthDbContext reports,
    IProjectSnapshotRepository projects,
    IUserSnapshotRepository users,
    IClock clock
) : IPersonHoursReport
{
    public async Task<Slice<PersonHoursItem>> ListAsync(
        OrganizationId organizationId,
        DateOnly month,
        PageRequest page,
        CancellationToken ct
    )
    {
        var months = reports
            .Months.AsNoTracking()
            .Where(m => m.OrganizationId == organizationId.Value && m.Month == month);

        // Two sources make one list, so its order is made here: of the names only, the hours are read for one page.
        var booked = await months
            .Select(m => new Listed(m.PersonId, m.PersonName, null))
            .ToListAsync(ct);
        var missing = await MissingAsync(
            organizationId,
            month,
            [.. booked.Select(person => person.Id)],
            ct
        );
        var listed = booked
            .Concat(missing)
            .OrderBy(person => person.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(person => person.Id)
            .Skip(page.Skip)
            .Take(page.Take)
            .ToList();

        var ids = listed.Where(person => person.Missing is null).Select(person => person.Id);
        var hours = await ReadAsync(months.Where(m => ids.Contains(m.PersonId)), ct);
        return page.ToSlice<PersonHoursItem>([
            .. listed.Select(person => person.Missing ?? hours[person.Id]),
        ]);
    }

    /// <summary>Those who could have booked hours in the month, and still can, but have none.</summary>
    private async Task<IReadOnlyList<Listed>> MissingAsync(
        OrganizationId organizationId,
        DateOnly month,
        HashSet<Guid> booked,
        CancellationToken ct
    )
    {
        // Hours cannot be booked ahead, so nobody is late with a month to come.
        if (month > DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            return [];

        var lastDay = month.AddMonths(1).AddDays(-1);
        var projectsOf = (await projects.GetProjectsInProgressAsync(organizationId, ct))
            .SelectMany(project =>
                project
                    .Members.Where(member => member.IsWithin(month, lastDay))
                    .Select(member => member.UserId)
                    .Distinct()
                    .Select(userId => (UserId: userId, Project: project))
            )
            .Where(membership => !booked.Contains(membership.UserId))
            .ToLookup(membership => membership.UserId, membership => membership.Project);

        return
        [
            .. (await users.ListUsersAsync(organizationId, ct))
                .Where(user => projectsOf.Contains(user.Id))
                .Select(user => new Listed(
                    user.Id,
                    user.DisplayName,
                    new PersonHoursItem(
                        user.Id,
                        user.DisplayName,
                        null,
                        0,
                        0,
                        [
                            .. projectsOf[user.Id]
                                .OrderBy(project => project.Name, StringComparer.OrdinalIgnoreCase)
                                .ThenBy(project => project.Id)
                                .Select(project => new PersonHoursProject(
                                    project.Id,
                                    project.Name,
                                    project.ClientName,
                                    0,
                                    0
                                )),
                        ]
                    )
                )),
        ];
    }

    private static async Task<Dictionary<Guid, PersonHoursItem>> ReadAsync(
        IQueryable<PersonMonthRow> months,
        CancellationToken ct
    )
    {
        // Named columns, so the entries of every day are not read with them.
        var rows = await months
            .Select(m => new
            {
                m.PersonId,
                m.PersonName,
                m.Status,
                m.BookedHours,
                m.ApprovedHours,
                Projects = m
                    .Projects.OrderBy(p => p.ProjectName)
                    .ThenBy(p => p.ProjectId)
                    .Select(p => new PersonHoursProject(
                        p.ProjectId,
                        p.ProjectName,
                        p.ClientName,
                        p.BookedHours,
                        p.ApprovedHours
                    ))
                    .ToList(),
            })
            .ToListAsync(ct);
        return rows.ToDictionary(
            row => row.PersonId,
            row => new PersonHoursItem(
                row.PersonId,
                row.PersonName,
                Enum.Parse<TimesheetStatus>(row.Status),
                row.BookedHours,
                row.ApprovedHours,
                row.Projects
            )
        );
    }

    /// <param name="Missing">The whole row of somebody without hours; null when the tables have it.</param>
    private sealed record Listed(Guid Id, string Name, PersonHoursItem? Missing);
}
