using System.Globalization;
using SoftHouse.Delivery.Contracts;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Identifiers;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using Wolverine.Marten;

namespace SoftHouse.Sales.Integration;

/// <summary>
/// The project we sold is running out of hours: its salesperson should call the client about more. The opportunity is
/// won, so people can plan nothing on it any more; this is the one thing that still can be added.
/// </summary>
public static class ProjectBudgetThresholdReachedHandler
{
    public static readonly TimeSpan TimeToCall = TimeSpan.FromDays(2);

    /// <summary>The broker may deliver a message more than once; only the first one plans the call.</summary>
    [AggregateHandler]
    public static Wolverine.Marten.Events Handle(
        ProjectBudgetThresholdReached message,
        Opportunity? opportunity,
        IClock clock
    )
    {
        var found = OrganizationAccess.Found(
            opportunity,
            OrganizationId.From(message.OrganizationId),
            "Opportunity",
            message.OpportunityId
        );
        var followUpId = NamedGuid.From(
            $"budget-threshold/{message.ProjectId:N}/{message.ThresholdPercent}"
        );
        if (found.HasFollowUp(followUpId))
            return [];

        // From now, not from the message: a call planned late still leaves the time to make it.
        var now = clock.UtcNow;
        return
        [
            new FollowUpScheduled(
                found.Id,
                message.OrganizationId,
                followUpId,
                FollowUpKind.PhoneCall,
                now + TimeToCall,
                NoteOf(message),
                null,
                now
            ),
        ];
    }

    private static string NoteOf(ProjectBudgetThresholdReached message)
    {
        var percent = message.UsedHours / message.BudgetHours * 100;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{message.ProjectName}: {percent:0.#}% of the sold hours are used ({message.UsedHours:0.##} of {message.BudgetHours:0.##}). Talk about extending the contract."
        );
    }
}
