using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Events;

namespace SoftHouse.Timesheets.Domain;

/// <summary>One month of one person, with all the hours they booked. Rebuilt from its stream, never stored.</summary>
public sealed class Timesheet : IOrganizationDomain
{
    private readonly Dictionary<Guid, TimeEntry> _entries = [];

    private Timesheet() { }

    public Guid Id { get; private set; }

    public OrganizationId OrganizationId { get; private set; }

    public static Timesheet Create(TimesheetOpened @event) =>
        new()
        {
            Id = @event.TimesheetId,
            OrganizationId = OrganizationId.From(@event.OrganizationId),
        };

    public bool HasEntry(Guid entryId) => _entries.ContainsKey(entryId);

    /// <summary>Without the entry that is being changed (<paramref name="except"/>): its old hours do not count.</summary>
    public decimal HoursOn(DateOnly day, Guid? except) =>
        _entries
            .Values.Where(entry => entry.Day == day && entry.Id != except)
            .Sum(entry => entry.Hours);

    public void Apply(TimeEntryLogged @event) => _entries[@event.Entry.Id] = @event.Entry;

    public void Apply(TimeEntryChanged @event) => _entries[@event.Entry.Id] = @event.Entry;

    public void Apply(TimeEntryRemoved @event) => _entries.Remove(@event.EntryId);
}
