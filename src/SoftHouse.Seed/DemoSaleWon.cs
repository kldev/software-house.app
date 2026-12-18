using Wolverine.Attributes;

namespace SoftHouse.Seed;

/// <summary>
/// The baton of the story: Sales has played its part of this sale, the delivery goes on from here. Sent next to the
/// real <c>OpportunityWon</c>, which alone creates the project, and possibly handled before it.
/// </summary>
/// <param name="WonAt">The moment of the story; the delivery counts its days from it.</param>
[MessageIdentity("seed.demo-sale-won")]
public sealed record DemoSaleWon(
    Guid OpportunityId,
    Guid OrganizationId,
    DeliveryCourse Course,
    DateTimeOffset WonAt
)
{
    public const string Exchange = "seed.demo-sale-won";
    public const string OperationsQueue = "operations.seed.demo-sale-won";
}

/// <summary>How far the delivery has come by today.</summary>
public enum DeliveryCourse
{
    /// <summary>Just sold, nobody runs it yet.</summary>
    Waiting = 1,
    Running = 2,
    OnHold = 3,
    Finished = 4,
}
