using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Domain;

/// <summary>One period of a person on the project. Somebody who comes back has another one.</summary>
/// <param name="WorkTypes">What the person may book hours on.</param>
/// <param name="To">The last day, included; null while it is open.</param>
public sealed record TeamMember(
    UserRef Person,
    IReadOnlyList<WorkType> WorkTypes,
    DateOnly From,
    DateOnly? To
)
{
    public bool Overlaps(DateOnly from, DateOnly? to) =>
        (To is null || from <= To) && (to is null || From <= to);
}

public static class Team
{
    /// <summary>
    /// The team without this person from a day on. What was before that day stays: hours may be booked on it.
    /// </summary>
    public static IReadOnlyList<TeamMember> Without(
        this IReadOnlyList<TeamMember> team,
        Guid userId,
        DateOnly from
    ) =>
        [
            .. team.Where(member => member.Person.Id != userId || member.From < from)
                .Select(member =>
                    member.Person.Id == userId && member.Overlaps(from, null)
                        ? member with
                        {
                            To = from.AddDays(-1),
                        }
                        : member
                ),
        ];
}
