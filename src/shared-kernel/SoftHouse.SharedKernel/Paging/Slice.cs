namespace SoftHouse.SharedKernel.Paging;

/// <summary>One page of a list and whether another follows.</summary>
public sealed record Slice<T>(IReadOnlyList<T> Content, bool HasMore);
