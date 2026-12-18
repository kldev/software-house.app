namespace SoftHouse.SharedKernel.Snapshots;

// The part of a snapshot an event keeps: how the thing was called when the event happened. A later rename at its
// owner does not change it, on purpose.

public sealed record ClientRef(Guid Id, string Name);

public sealed record UserRef(Guid Id, string DisplayName);

public sealed record ProjectRef(Guid Id, string Name, string ClientName);
