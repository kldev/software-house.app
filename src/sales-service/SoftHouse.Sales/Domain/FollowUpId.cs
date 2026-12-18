using System.Text.Json.Serialization;
using SoftHouse.SharedKernel.Identifiers;

namespace SoftHouse.Sales.Domain;

[JsonConverter(typeof(TypedIdJsonConverter<FollowUpId>))]
public readonly record struct FollowUpId : ITypedId<FollowUpId>
{
    private FollowUpId(Guid value) => Value = value;

    public Guid Value { get; }

    public static FollowUpId New() => new(Guid.CreateVersion7());

    public static FollowUpId From(Guid value) => new(TypedId.NotEmpty(value, nameof(FollowUpId)));

    public override string ToString() => Value.ToString();
}
