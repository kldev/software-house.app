using Marten;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Application.Port;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Projections;

namespace SoftHouse.Timesheets.Infrastructure.Query;

internal sealed class TimesheetQueries(IQuerySession session) : ITimesheetQueries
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
            ?? new TimesheetDetails(id, organizationId.Value, person, month, []);
    }
}
