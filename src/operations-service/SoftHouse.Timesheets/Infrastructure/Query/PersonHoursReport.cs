using Microsoft.EntityFrameworkCore;
using SoftHouse.Reports.ReadModel;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Application.Port;
using SoftHouse.Timesheets.Domain;

namespace SoftHouse.Timesheets.Infrastructure.Query;

internal sealed class PersonHoursReport(PersonMonthDbContext reports) : IPersonHoursReport
{
    public async Task<Slice<PersonHoursItem>> ListAsync(
        OrganizationId organizationId,
        DateOnly month,
        PageRequest page,
        CancellationToken ct
    )
    {
        // Named columns, so the entries of every day are not read with them.
        var rows = await reports
            .Months.AsNoTracking()
            .Where(m => m.OrganizationId == organizationId.Value && m.Month == month)
            .OrderBy(m => m.PersonName)
            .ThenBy(m => m.Id)
            .Skip(page.Skip)
            .Take(page.Take)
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

        return page.ToSlice<PersonHoursItem>([
            .. rows.Select(row => new PersonHoursItem(
                row.PersonId,
                row.PersonName,
                Enum.Parse<TimesheetStatus>(row.Status),
                row.BookedHours,
                row.ApprovedHours,
                row.Projects
            )),
        ]);
    }
}
