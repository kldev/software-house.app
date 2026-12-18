using JasperFx.Events;
using Marten;
using Marten.EntityFrameworkCore;
using SoftHouse.Reports.ReadModel;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;

namespace SoftHouse.Timesheets.Projections;

/// <summary>Fills the tables of people's hours from the timesheets' events, by the async daemon.</summary>
public sealed class PersonMonthProjection
    : EfCoreSingleStreamProjection<PersonMonthRow, Guid, PersonMonthDbContext>
{
    public override PersonMonthRow? ApplyEvent(
        PersonMonthRow? snapshot,
        Guid identity,
        IEvent @event,
        PersonMonthDbContext dbContext,
        IQuerySession session
    )
    {
        var row = @event.Data is TimesheetOpened opened ? NewRow(opened) : snapshot;
        if (row is null)
            return null;

        switch (@event.Data)
        {
            case TimeEntryLogged logged:
                Book(row, logged.Entry);
                break;
            case TimeEntryChanged changed:
                Book(row, changed.Entry);
                break;
            case TimeEntryRemoved removed:
                row.Entries.RemoveAll(entry => entry.EntryId == removed.EntryId);
                Sum(row);
                break;
            case TimesheetSubmitted:
                row.Status = nameof(TimesheetStatus.Submitted);
                break;
            case TimesheetRejected:
                row.Status = nameof(TimesheetStatus.Rejected);
                break;
            case TimesheetCorrectionStarted:
                row.Status = nameof(TimesheetStatus.Correcting);
                break;
            case TimesheetFullyApproved:
                row.Status = nameof(TimesheetStatus.Approved);
                foreach (var project in row.Projects)
                    project.ApprovedHours = project.BookedHours;
                Sum(row);
                break;
        }

        row.UpdatedAt = @event.Timestamp.ToUniversalTime();
        return row;
    }

    private static PersonMonthRow NewRow(TimesheetOpened @event) =>
        new()
        {
            Id = @event.TimesheetId,
            OrganizationId = @event.OrganizationId,
            PersonId = @event.Person.Id,
            PersonName = @event.Person.DisplayName,
            Month = @event.Month,
            Status = nameof(TimesheetStatus.Open),
        };

    /// <summary>A new entry, or the same one as it is after a change.</summary>
    private static void Book(PersonMonthRow row, TimeEntry booked)
    {
        var entry = row.Entries.Find(entry => entry.EntryId == booked.Id);
        if (entry is null)
        {
            entry = new PersonMonthEntryRow { EntryId = booked.Id };
            row.Entries.Add(entry);
        }

        entry.Day = booked.Day;
        entry.ProjectId = booked.Project.Id;
        entry.ProjectName = booked.Project.Name;
        entry.ClientName = booked.Project.ClientName;
        entry.WorkType = booked.WorkType.ToString();
        entry.Hours = booked.Hours;
        Sum(row);
    }

    private static void Sum(PersonMonthRow row)
    {
        foreach (var entry in row.Entries)
            if (row.Projects.TrueForAll(project => project.ProjectId != entry.ProjectId))
                row.Projects.Add(
                    new PersonMonthProjectRow
                    {
                        ProjectId = entry.ProjectId,
                        ProjectName = entry.ProjectName,
                        ClientName = entry.ClientName,
                    }
                );
        foreach (var project in row.Projects)
            project.BookedHours = row
                .Entries.Where(entry => entry.ProjectId == project.ProjectId)
                .Sum(entry => entry.Hours);
        // Approved hours stay visible until their removal is approved too.
        row.Projects.RemoveAll(project => project is { BookedHours: 0, ApprovedHours: 0 });

        row.BookedHours = row.Projects.Sum(project => project.BookedHours);
        row.ApprovedHours = row.Projects.Sum(project => project.ApprovedHours);
    }
}
