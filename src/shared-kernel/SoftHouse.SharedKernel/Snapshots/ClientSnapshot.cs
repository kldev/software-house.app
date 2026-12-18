namespace SoftHouse.SharedKernel.Snapshots;

/// <summary>A client as of its last event. Sales owns clients; another host gets one only inside an integration event.</summary>
public sealed record ClientSnapshot(Guid Id, string Name, string? TaxId)
{
    public ClientRef ToRef() => new(Id, Name);
}
