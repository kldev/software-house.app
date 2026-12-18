using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;

namespace SoftHouse.Timesheets.Projections;

/// <summary>A person's month with its entries. Built from the stream on each read, never stored.</summary>
/// <param name="Month">Its first day.</param>
/// <param name="Entries">In the order they were booked.</param>
public sealed record TimesheetDetails(
    Guid Id,
    Guid OrganizationId,
    UserRef Person,
    DateOnly Month,
    IReadOnlyList<TimeEntry> Entries
)
{
    public decimal TotalHours => Entries.Sum(entry => entry.Hours);

    public static TimesheetDetails Create(TimesheetOpened @event) =>
        new(@event.TimesheetId, @event.OrganizationId, @event.Person, @event.Month, []);

    public TimesheetDetails Apply(TimeEntryLogged @event) =>
        this with
        {
            Entries = [.. Entries, @event.Entry],
        };

    public TimesheetDetails Apply(TimeEntryChanged @event) =>
        this with
        {
            Entries =
            [
                .. Entries.Select(entry => entry.Id == @event.Entry.Id ? @event.Entry : entry),
            ],
        };

    public TimesheetDetails Apply(TimeEntryRemoved @event) =>
        this with
        {
            Entries = [.. Entries.Where(entry => entry.Id != @event.EntryId)],
        };
}
