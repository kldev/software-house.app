using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using Wolverine.Marten;

namespace SoftHouse.Sales.Application.ScheduleFollowUp;

public static class ScheduleFollowUpHandler
{
    public const string KindMessage = "Kind must be PhoneCall, Meeting or Email.";
    public const string DueAtMessage = "Due time is required and must be in the future.";

    /// <summary>People plan only while the opportunity is open.</summary>
    [AggregateHandler]
    public static (FollowUpScheduled, Wolverine.Marten.Events) Handle(
        ScheduleFollowUp command,
        Opportunity? opportunity,
        IClock clock
    )
    {
        var found = SalesAccess.OpportunityToChange(
            opportunity,
            command.OpportunityId,
            command.OrganizationId,
            command.Actor
        );
        var now = clock.UtcNow;
        var kind = command.Kind.GetValueOrDefault();
        var dueAt = command.DueAt.GetValueOrDefault().ToUniversalTime();
        var errors = new Errors();
        errors.Require(Enum.IsDefined(kind), KindMessage, nameof(command.Kind));
        errors.Require(dueAt > now, DueAtMessage, nameof(command.DueAt));
        var note = errors.Take(FollowUpNote.TryCreate(command.Note), nameof(command.Note));
        errors.ThrowIfAny();

        var @event = new FollowUpScheduled(
            found.Id,
            command.OrganizationId,
            FollowUpId.New().Value,
            kind,
            dueAt,
            note.Value,
            command.Actor.User,
            now
        );
        return (@event, [@event]);
    }
}
