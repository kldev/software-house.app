namespace SoftHouse.People.Documents;

/// <summary>A company that uses the system. Its id is in every token of its people and on everything that is theirs.</summary>
public sealed record Organization(Guid Id, string Name);
