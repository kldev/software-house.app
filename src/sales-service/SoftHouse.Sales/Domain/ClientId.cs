using System.Text.Json.Serialization;
using SoftHouse.SharedKernel.Identifiers;

namespace SoftHouse.Sales.Domain;

[JsonConverter(typeof(TypedIdJsonConverter<ClientId>))]
public readonly record struct ClientId : ITypedId<ClientId>
{
    private ClientId(Guid value) => Value = value;

    public Guid Value { get; }

    public static ClientId New() => new(Guid.CreateVersion7());

    public static ClientId From(Guid value) => new(TypedId.NotEmpty(value, nameof(ClientId)));

    public override string ToString() => Value.ToString();
}
