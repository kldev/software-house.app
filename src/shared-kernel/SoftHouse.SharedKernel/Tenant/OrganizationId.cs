using System.Text.Json.Serialization;
using SoftHouse.SharedKernel.Identifiers;

namespace SoftHouse.SharedKernel.Tenant;

/// <summary>The tenant: every aggregate, document and index starts with it.</summary>
[JsonConverter(typeof(TypedIdJsonConverter<OrganizationId>))]
public readonly record struct OrganizationId : ITypedId<OrganizationId>
{
    private OrganizationId(Guid value) => Value = value;

    public Guid Value { get; }

    public static OrganizationId New() => new(Guid.CreateVersion7());

    public static OrganizationId From(Guid value) =>
        new(TypedId.NotEmpty(value, nameof(OrganizationId)));

    public override string ToString() => Value.ToString();
}
