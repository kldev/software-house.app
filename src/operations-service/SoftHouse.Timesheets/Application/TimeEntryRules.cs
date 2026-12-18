using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Validation;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Domain.ValueObjects;

namespace SoftHouse.Timesheets.Application;

/// <summary>An entry as the person wrote it, not checked yet.</summary>
public sealed record TimeEntryInput(
    Guid? ProjectId,
    DateOnly? Day,
    WorkType? WorkType,
    decimal? Hours,
    string? Description
);

/// <summary>What makes an entry valid, the same for a new one and a changed one. It reads and refuses, never writes.</summary>
public static class TimeEntryRules
{
    private const decimal MaxHoursPerDay = 24m;

    public const string ProjectRequiredMessage = "Project is required.";
    public const string DayRequiredMessage = "Day is required.";
    public const string FutureDayMessage = "Hours cannot be booked on a future day.";
    public const string WorkTypeMessage = "Work type must be one of the known values.";
    public const string HoursMessage =
        "Hours must be positive, at most 24, in quarters of an hour (0.25).";
    public const string ProjectStatusMessage =
        "Hours can be booked only on a project that has started and is not closed.";
    public const string NotOnTeamMessage = "You are not on the team of this project on that day.";

    public const string NotEditableMessage =
        "This month was sent for approval. Its hours can be changed after a manager rejects it or, once it is approved, after you start a correction.";

    public static string WorkTypeNotYoursMessage(WorkType workType) =>
        $"On this project you cannot book {workType} on that day.";

    public static string DayTotalMessage(decimal total) =>
        FormattableString.Invariant($"That day would have {total} hours; it has only 24.");

    /// <summary>Started and not closed. On hold too: work done before the break can still be booked.</summary>
    public static bool IsInProgress(ProjectSnapshot project) =>
        project.Status is ProjectSnapshotStatus.Active or ProjectSnapshotStatus.OnHold;

    /// <summary>
    /// The entry under <paramref name="entryId"/>, new or existing, when it may be booked. Without a
    /// <paramref name="timesheet"/> the person has no hours in that month yet.
    /// </summary>
    /// <exception cref="ValidationException">
    /// With everything that is wrong in the fields, or else everything the project and the day do not allow.
    /// </exception>
    /// <exception cref="NotFoundException">There is no such project in this organization.</exception>
    public static async Task<TimeEntry> CheckAsync(
        TimeEntryInput input,
        Guid entryId,
        Guid personId,
        OrganizationId organizationId,
        Timesheet? timesheet,
        IProjectSnapshotRepository projects,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var errors = new Errors();
        var projectId = input.ProjectId.GetValueOrDefault();
        var day = input.Day.GetValueOrDefault();
        var workType = input.WorkType.GetValueOrDefault();
        var hours = input.Hours.GetValueOrDefault();
        errors.Require(projectId != Guid.Empty, ProjectRequiredMessage, nameof(input.ProjectId));
        errors.Require(input.Day is not null, DayRequiredMessage, nameof(input.Day));
        // East of Greenwich the next day begins while it is still today in UTC.
        errors.Require(
            day <= DateOnly.FromDateTime(now.UtcDateTime).AddDays(1),
            FutureDayMessage,
            nameof(input.Day)
        );
        errors.Require(Enum.IsDefined(workType), WorkTypeMessage, nameof(input.WorkType));
        errors.Require(
            hours is > 0 and <= MaxHoursPerDay && hours % 0.25m == 0,
            HoursMessage,
            nameof(input.Hours)
        );
        var description = errors.Take(
            EntryDescription.TryCreate(input.Description),
            nameof(input.Description)
        );
        errors.ThrowIfAny();

        var project = await projects.GetProjectAsync(projectId, organizationId, ct)
            ?? throw new NotFoundException("Project", projectId);
        errors.Require(IsInProgress(project), ProjectStatusMessage, nameof(input.ProjectId));
        var membership = project.Members.FirstOrDefault(member =>
            member.UserId == personId
            && member.From <= day
            && (member.To is null || day <= member.To)
        );
        errors.Require(membership is not null, NotOnTeamMessage, nameof(input.Day));
        errors.Require(
            membership is null || membership.WorkTypes.Contains(workType),
            WorkTypeNotYoursMessage(workType),
            nameof(input.WorkType)
        );
        var total = hours + (timesheet?.HoursOn(day, except: entryId) ?? 0);
        errors.Require(total <= MaxHoursPerDay, DayTotalMessage(total), nameof(input.Hours));
        errors.ThrowIfAny();

        return new TimeEntry(entryId, day, project.ToRef(), workType, hours, description.Value);
    }

    /// <exception cref="BusinessRuleException">The month waits for approval or has it.</exception>
    public static void CheckEditable(Timesheet? timesheet)
    {
        if (timesheet is { CanBeChanged: false })
            throw new BusinessRuleException(NotEditableMessage);
    }

    /// <summary>The timesheet that has this entry. The first line of a handler that changes one.</summary>
    /// <exception cref="NotFoundException">The person has no such entry in that month.</exception>
    /// <exception cref="BusinessRuleException">The month waits for approval or has it.</exception>
    public static Timesheet WithEntry(Timesheet? timesheet, Guid organizationId, Guid entryId)
    {
        var found = OrganizationAccess.Found(
            timesheet,
            OrganizationId.From(organizationId),
            "Time entry",
            entryId
        );
        if (!found.HasEntry(entryId))
            throw new NotFoundException("Time entry", entryId);
        CheckEditable(found);
        return found;
    }
}
