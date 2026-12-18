namespace SoftHouse.Web.Api;

/// <summary>Why a call failed, in words for people.</summary>
/// <param name="Messages">Everything there is to say.</param>
/// <param name="Fields">The same messages under the field of the request they are about, for those that have one.</param>
public sealed record Refusal(
    IReadOnlyList<string> Messages,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Fields
)
{
    /// <summary>Nothing went wrong.</summary>
    public static Refusal None { get; } = new([], new Dictionary<string, IReadOnlyList<string>>());
}
