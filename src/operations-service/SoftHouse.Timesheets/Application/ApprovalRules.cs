using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Domain;

namespace SoftHouse.Timesheets.Application;

/// <summary>Who may decide about a project's part of a month, and when. It reads and refuses, never writes.</summary>
public static class ApprovalRules
{
    private const string NotManagerMessage =
        "Only the manager of this project can see and approve its hours.";
    public const string NotWaitingMessage = "These hours are not waiting for approval.";
    public const string SubmissionRequiredMessage = "Submission is required.";
    private const string SentAgainMessage =
        "The month was corrected and sent again. Read it before you decide.";

    /// <summary>Whoever runs the project now, not when the hours were booked.</summary>
    /// <exception cref="NotFoundException">There is no such project in this organization.</exception>
    /// <exception cref="ForbiddenException">Somebody else runs it.</exception>
    public static async Task CheckManagerAsync(
        Guid projectId,
        OrganizationId organizationId,
        Guid callerId,
        IProjectSnapshotRepository projects,
        CancellationToken ct
    )
    {
        var project = await projects.GetProjectAsync(projectId, organizationId, ct)
            ?? throw new NotFoundException("Project", projectId);
        if (project.ManagerId != callerId)
            throw new ForbiddenException(NotManagerMessage);
    }

    /// <summary>The month and its project, when this manager may decide about it now.</summary>
    /// <exception cref="ValidationException">The request does not say which submission the manager saw.</exception>
    /// <exception cref="BusinessRuleException">It was not sent, or this part is already decided.</exception>
    /// <exception cref="ConflictException">The manager saw an older submission, with other hours.</exception>
    /// <inheritdoc cref="CheckManagerAsync"/>
    public static async Task<(Timesheet Timesheet, ProjectRef Project)> WaitingAsync(
        Timesheet? timesheet,
        Decision decision,
        IProjectSnapshotRepository projects,
        CancellationToken ct
    )
    {
        var organizationId = OrganizationId.From(decision.OrganizationId);
        var found = OrganizationAccess.Found(
            timesheet,
            organizationId,
            "Timesheet",
            decision.TimesheetId
        );
        await CheckManagerAsync(
            decision.ProjectId,
            organizationId,
            decision.Manager.Id,
            projects,
            ct
        );
        if (decision.Submission is null)
            throw new ValidationException(SubmissionRequiredMessage);
        var project = found.Waiting(decision.ProjectId)
            ?? throw new BusinessRuleException(NotWaitingMessage);
        return found.Submission == decision.Submission
            ? (found, project)
            : throw new ConflictException(SentAgainMessage);
    }
}

/// <param name="Submission">The one the manager saw.</param>
public sealed record Decision(
    Guid TimesheetId,
    Guid ProjectId,
    Guid OrganizationId,
    int? Submission,
    UserRef Manager
);
