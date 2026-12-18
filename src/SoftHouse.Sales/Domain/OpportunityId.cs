using System.Text.Json.Serialization;
using SoftHouse.SharedKernel.Identifiers;

namespace SoftHouse.Sales.Domain;

[JsonConverter(typeof(TypedIdJsonConverter<OpportunityId>))]
public readonly record struct OpportunityId : ITypedId<OpportunityId>
{
    private OpportunityId(Guid value) => Value = value;

    public Guid Value { get; }

    /// <summary>Time-ordered: the list sorts by it, newest first.</summary>
    public static OpportunityId New() => new(Guid.CreateVersion7());

    public static OpportunityId From(Guid value) =>
        new(TypedId.NotEmpty(value, nameof(OpportunityId)));

    public override string ToString() => Value.ToString();
}
