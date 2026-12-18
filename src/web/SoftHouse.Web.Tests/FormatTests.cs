using SoftHouse.Web.Common;

namespace SoftHouse.Web.Tests;

public sealed class FormatTests
{
    [Theory]
    [InlineData("OnHold", "On hold")]
    [InlineData("Won", "Won")]
    [InlineData("TimeAndMaterials", "Time and materials")]
    [InlineData("DevOps", "DevOps")]
    [InlineData(null, "")]
    public void Words_reads_a_name_of_the_api(string? name, string expected) =>
        Assert.Equal(expected, Format.Words(name));

    [Fact]
    public void Money_groups_thousands_and_names_the_currency() =>
        Assert.Equal("1\u00a0234\u00a0567.50\u00a0PLN", Format.Money(1234567.50m, "PLN"));

    [Fact]
    public void Money_without_an_amount_is_a_dash() => Assert.Equal("-", Format.Money(null, "EUR"));

    [Fact]
    public void A_phone_number_is_dialled_without_its_separators() =>
        Assert.Equal("+12025550101", Format.Dial("+1 (202) 555-0101"));

    [Theory]
    [InlineData("Ann van Berg", "AV")]
    [InlineData("ann", "A")]
    [InlineData(null, "")]
    public void Initials_are_up_to_two_letters(string? name, string expected) =>
        Assert.Equal(expected, Format.Initials(name));
}
