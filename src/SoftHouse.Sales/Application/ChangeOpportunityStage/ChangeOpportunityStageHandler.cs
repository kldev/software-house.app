using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using Wolverine.Marten;

namespace SoftHouse.Sales.Application.ChangeOpportunityStage;

public static class ChangeOpportunityStageHandler
{
    public const string FromMessage = "From must be one of the known stages.";
    public const string ToMessage = "To must be one of the known stages.";
    public const string SameStageMessage = "From and To are the same stage.";

    public static string MovedMessage(OpportunityStage stage) =>
        $"The opportunity is at stage {stage} now. Read it again and retry.";

    /// <summary>
    /// Any open stage can follow any other: a negotiation may go back to a new proposal. Of two simultaneous changes
    /// the later one is run again by Wolverine's retry, and then its <c>From</c> is out of date.
    /// </summary>
    [AggregateHandler]
    public static (OpportunityStageChanged, Wolverine.Marten.Events) Handle(
        ChangeOpportunityStage command,
        Opportunity? opportunity,
        IClock clock
    )
    {
        var found = OrganizationAccess.Found(
            opportunity,
            OrganizationId.From(command.OrganizationId),
            "Opportunity",
            command.OpportunityId
        );
        SalesAccess.RequireMayChange(found, command.Actor);
        var (from, to) = CheckValues(command);
        if (found.Stage != from)
            throw new ConflictException(MovedMessage(found.Stage));

        var @event = new OpportunityStageChanged(
            found.Id,
            command.OrganizationId,
            from,
            to,
            command.Actor.User,
            clock.UtcNow
        );
        // Twice on purpose: the first is the reply to the caller, the second is appended to the stream.
        return (@event, [@event]);
    }

    private static (OpportunityStage From, OpportunityStage To) CheckValues(
        ChangeOpportunityStage command
    )
    {
        var from = command.From.GetValueOrDefault();
        var to = command.To.GetValueOrDefault();
        var errors = new Errors();
        errors.Require(Enum.IsDefined(from), FromMessage);
        errors.Require(Enum.IsDefined(to), ToMessage);
        errors.ThrowIfAny();
        errors.Require(from != to, SameStageMessage);
        errors.ThrowIfAny();
        return (from, to);
    }
}
