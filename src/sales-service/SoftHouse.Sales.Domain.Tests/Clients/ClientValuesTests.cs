using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.Sales.Domain.Tests.Clients;

public sealed class ClientValuesTests
{
    [Fact]
    public void Name_loses_stray_spaces_and_keeps_its_case()
    {
        var name = ClientName.Create("  Acme \t  Robotics ");

        Assert.Equal("Acme Robotics", name.Value);
        Assert.Equal(ClientName.Create("ACME robotics").UniqueKey, name.UniqueKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Name_is_required(string? value) =>
        Assert.Equal((null, ClientName.RequiredMessage), ClientName.TryCreate(value));

    [Fact]
    public void Name_has_a_limit()
    {
        var longest = new string('a', ClientName.MaxLength);

        Assert.Equal(longest, ClientName.Create(longest).Value);
        Assert.Equal((null, ClientName.TooLongMessage), ClientName.TryCreate(longest + "a"));
    }

    [Theory]
    [InlineData("pl 000-000.00-00", "PL0000000000")]
    [InlineData("12345", "12345")]
    [InlineData("12345678901234567890", "12345678901234567890")]
    public void Tax_id_is_one_value_however_it_was_written(string written, string stored) =>
        Assert.Equal(stored, TaxId.Create(written).Value);

    [Theory]
    [InlineData(null)]
    [InlineData("1234")]
    [InlineData("- . -")]
    [InlineData("123456789012345678901")]
    [InlineData("12345/67")]
    [InlineData("ŁÓDŹ12345")]
    public void Tax_id_of_another_shape_is_refused(string? value)
    {
        Assert.Equal((null, TaxId.InvalidMessage), TaxId.TryCreate(value));
        Assert.Throws<InvalidValueException>(() => TaxId.Create(value));
    }
}
