namespace SoftHouse.Reports.ReadModel;

/// <summary>
/// One month of one person in <c>reports.person_month</c>. Meant to be read with plain SQL too, so a name instead of a
/// number stands for the status. Somebody who booked nothing in a month has no row for it.
/// </summary>
public sealed class PersonMonthRow
{
    /// <summary>The id of the timesheet.</summary>
    public Guid Id { get; init; }

    public Guid OrganizationId { get; init; }

    public Guid PersonId { get; init; }

    public string PersonName { get; init; } = "";

    /// <summary>Its first day.</summary>
    public DateOnly Month { get; init; }

    public string Status { get; set; } = "";

    /// <summary>What the person has in the month now, approved or not.</summary>
    public decimal BookedHours { get; set; }

    /// <summary>As of the last approval of the whole month; a correction changes it only once it is approved.</summary>
    public decimal ApprovedHours { get; set; }

    /// <summary>When the last event in the row was stored.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    public List<PersonMonthProjectRow> Projects { get; init; } = [];

    public List<PersonMonthEntryRow> Entries { get; init; } = [];
}

/// <summary>One project in a person's month, in <c>reports.person_month_project</c>.</summary>
public sealed class PersonMonthProjectRow
{
    public Guid ProjectId { get; init; }

    public string ProjectName { get; init; } = "";

    public string ClientName { get; init; } = "";

    /// <summary>0 when a correction took away all the approved hours.</summary>
    public decimal BookedHours { get; set; }

    public decimal ApprovedHours { get; set; }
}

/// <summary>Hours of one day, in <c>reports.person_month_entry</c>: what the sums above are made of.</summary>
public sealed class PersonMonthEntryRow
{
    public Guid EntryId { get; init; }

    public DateOnly Day { get; set; }

    public Guid ProjectId { get; set; }

    public string ProjectName { get; set; } = "";

    public string ClientName { get; set; } = "";

    // ReSharper disable once UnusedAutoPropertyAccessor.Global - a column for those who read the table with SQL
    public string WorkType { get; set; } = "";

    public decimal Hours { get; set; }
}
