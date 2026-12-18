using System.ComponentModel;

namespace SoftHouse.Sales.Domain;

/// <summary>
/// The open stages of the sales funnel. Closing an opportunity is an operation of its own, not a stage somebody sets.
/// The numbers are explicit because stored events hold them: never renumber, only add.
/// </summary>
[Description("Where the opportunity is in the sales funnel.")]
public enum OpportunityStage
{
    Lead = 1,
    Qualified = 2,
    Proposal = 3,
    Negotiation = 4,
}
