using Wolverine.Attributes;

namespace SoftHouse.Seed;

/// <summary>
/// The baton of the story: Sales has played its part, the delivery of everything it sold goes on from here. One message
/// for all sales, because people work on several projects in the same month. Sent next to the real <c>OpportunityWon</c>
/// messages, which alone create the projects, and possibly handled before them.
/// </summary>
/// <param name="ToldAt">The "today" of the story, the same however late the message is handled.</param>
[MessageIdentity("seed.demo-sales-won")]
public sealed record DemoSalesWon(
    Guid OrganizationId,
    IReadOnlyList<DemoSale> Sales,
    DateTimeOffset ToldAt
)
{
    public const string Exchange = "seed.demo-sales-won";
    public const string OperationsQueue = "operations.seed.demo-sales-won";
}

/// <param name="WonAt">The moment of the story; the delivery counts its days from it.</param>
public sealed record DemoSale(Guid OpportunityId, DeliveryCourse Course, DateTimeOffset WonAt);

/// <summary>How far the delivery has come by today.</summary>
public enum DeliveryCourse
{
    /// <summary>Just sold, nobody runs it yet.</summary>
    Waiting = 1,
    Running = 2,
    OnHold = 3,
    Finished = 4,
}
