using SoftHouse.ApiClient.Operations.Models;
using SoftHouse.Web.Common;

namespace SoftHouse.Web.Features.Timesheets;

/// <summary>One line of the sheet: a kind of work on a project.</summary>
public sealed record SheetRow(
    Guid ProjectId,
    string ProjectName,
    string ClientName,
    WorkType WorkType
);

/// <summary>
/// A person's month as a grid of days: a row for every kind of work they may book, and for whatever is already booked.
/// What it lets them do only spares a refusal; the API decides.
/// </summary>
public sealed class MonthSheet
{
    private readonly ILookup<(Guid ProjectId, WorkType WorkType, DateOnly Day), TimeEntry> _entries;
    private readonly ILookup<Guid, BookablePeriod> _periods;
    private readonly DateOnly _today;

    public MonthSheet(
        DateOnly month,
        TimesheetDetails details,
        IReadOnlyList<BookableProject> bookable,
        DateOnly today
    )
    {
        _today = today;
        Details = details;
        Days =
        [
            .. Enumerable
                .Range(0, DateTime.DaysInMonth(month.Year, month.Month))
                .Select(month.FirstOfMonth().AddDays),
        ];
        var entries = details.Entries ?? [];
        _entries = entries.ToLookup(entry =>
            (
                entry.Project?.Id ?? Guid.Empty,
                entry.WorkType.GetValueOrDefault(),
                entry.Day.GetValueOrDefault().ToDay()
            )
        );
        _periods = bookable
            .SelectMany(project =>
                (project.Periods ?? []).Select(period => (project.Project?.Id, Period: period))
            )
            .ToLookup(item => item.Id ?? Guid.Empty, item => item.Period);
        Rows =
        [
            .. bookable
                .SelectMany(project =>
                    (project.Periods ?? [])
                        .SelectMany(period => period.WorkTypes ?? [])
                        .Select(workType => RowOf(project.Project, workType))
                )
                .Concat(entries.Select(entry => RowOf(entry.Project, entry.WorkType)))
                // By what it is, not by the name: a project renamed in the middle of the month stays one row.
                .DistinctBy(row => (row.ProjectId, row.WorkType))
                .OrderBy(row => row.ProjectName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.ProjectId)
                .ThenBy(row => row.WorkType),
        ];
    }

    public TimesheetDetails Details { get; }

    public IReadOnlyList<DateOnly> Days { get; }

    public IReadOnlyList<SheetRow> Rows { get; }

    /// <summary>Until it is sent, and again after a manager sent it back or the person started a correction.</summary>
    public bool IsEditable =>
        Details.Status
            is TimesheetStatus.Open
                or TimesheetStatus.Rejected
                or TimesheetStatus.Correcting;

    /// <summary>A correction may take away all the hours; a new month without any has nothing to approve.</summary>
    public bool CanBeSent =>
        IsEditable && (Details.Entries is { Count: > 0 } || Details.Correction is not null);

    public bool CanBook(SheetRow row, DateOnly day) =>
        IsEditable
        && day <= _today
        && _periods[row.ProjectId]
            .Any(period =>
                period.WorkTypes?.Contains(row.WorkType) == true
                && period.From.GetValueOrDefault().ToDay() <= day
                && (period.To is not { } to || day <= to.ToDay())
            );

    public IReadOnlyList<TimeEntry> Entries(SheetRow row, DateOnly day) =>
        [.. _entries[(row.ProjectId, row.WorkType, day)]];

    public decimal Hours(SheetRow row, DateOnly day) => Sum(Entries(row, day));

    public decimal Hours(SheetRow row) => Days.Sum(day => Hours(row, day));

    public decimal Hours(DateOnly day) => Rows.Sum(row => Hours(row, day));

    private static decimal Sum(IEnumerable<TimeEntry> entries) =>
        entries.Sum(entry => entry.Hours.GetValueOrDefault());

    private static SheetRow RowOf(ProjectRef? project, WorkType? workType) =>
        new(
            project?.Id ?? Guid.Empty,
            project?.Name ?? "",
            project?.ClientName ?? "",
            workType.GetValueOrDefault()
        );
}
