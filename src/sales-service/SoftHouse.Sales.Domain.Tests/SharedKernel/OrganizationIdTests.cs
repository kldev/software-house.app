using System.Text.Json;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Identifiers;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Domain.Tests.SharedKernel;

public sealed class OrganizationIdTests
{
    [Fact]
    public void An_empty_guid_is_refused()
    {
        var thrown = Assert.Throws<InvalidValueException>(() => OrganizationId.From(Guid.Empty));

        Assert.Equal(TypedId.EmptyMessage(nameof(OrganizationId)), thrown.Message);
    }

    [Fact]
    public void Ids_of_the_same_guid_are_equal_and_new_ones_differ()
    {
        var value = Guid.NewGuid();

        Assert.Equal(OrganizationId.From(value), OrganizationId.From(value));
        Assert.NotEqual(OrganizationId.New(), OrganizationId.New());
    }

    [Fact]
    public void Json_is_the_plain_guid_and_reads_back()
    {
        var id = OrganizationId.New();

        var json = JsonSerializer.Serialize(id);

        Assert.Equal($"\"{id.Value}\"", json);
        Assert.Equal(id, JsonSerializer.Deserialize<OrganizationId>(json));
    }
}
