using System.ComponentModel;

namespace SoftHouse.Sales.Domain;

/// <summary>
/// The sales funnel. Won and Lost are final and are reached only by closing the opportunity, never by a stage change.
/// The numbers are explicit because stored events hold them: never renumber, only add.
/// </summary>
[Description("Where the opportunity is in the sales funnel. Won and Lost are final.")]
public enum OpportunityStage
{
    Lead = 1,
    Qualified = 2,
    Proposal = 3,
    Negotiation = 4,
    Won = 5,
    Lost = 6,
}

public static class OpportunityStages
{
    /// <summary>A known stage that is not final.</summary>
    public static bool IsOpen(this OpportunityStage stage) =>
        stage
            is OpportunityStage.Lead
                or OpportunityStage.Qualified
                or OpportunityStage.Proposal
                or OpportunityStage.Negotiation;
}
