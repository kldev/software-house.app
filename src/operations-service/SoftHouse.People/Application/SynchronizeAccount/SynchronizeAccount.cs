namespace SoftHouse.People.Application.SynchronizeAccount;

/// <summary>
/// Sent with every change of a person. It names only who: the handler reads the person as they are by then, so the order
/// of two such messages does not matter.
/// </summary>
public sealed record SynchronizeAccount(Guid PersonId);
