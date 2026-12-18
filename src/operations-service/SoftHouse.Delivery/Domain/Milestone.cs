namespace SoftHouse.Delivery.Domain;

/// <summary>A point the client can see: "First version" by a day.</summary>
/// <param name="ReachedAt">Null until the manager says it is reached.</param>
public sealed record Milestone(Guid Id, string Name, DateOnly DueOn, DateTimeOffset? ReachedAt);

public static class Milestones
{
    /// <summary>Kept in the order of their days, whatever order they were added in.</summary>
    public static IReadOnlyList<Milestone> With(
        this IReadOnlyList<Milestone> milestones,
        Milestone added
    ) => [.. milestones.Append(added).OrderBy(milestone => milestone.DueOn)];

    public static IReadOnlyList<Milestone> Reached(
        this IReadOnlyList<Milestone> milestones,
        Guid id,
        DateTimeOffset at
    ) =>
        [
            .. milestones.Select(milestone =>
                milestone.Id == id ? milestone with { ReachedAt = at } : milestone
            ),
        ];

    public static IReadOnlyList<Milestone> Without(
        this IReadOnlyList<Milestone> milestones,
        Guid id
    ) => [.. milestones.Where(milestone => milestone.Id != id)];
}
