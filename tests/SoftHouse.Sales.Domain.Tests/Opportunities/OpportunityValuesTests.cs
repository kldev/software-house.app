using System.Globalization;
using SoftHouse.Sales.Domain.ValueObjects;

namespace SoftHouse.Sales.Domain.Tests.Opportunities;

public sealed class OpportunityValuesTests
{
    [Fact]
    public void Title_has_a_limit()
    {
        var longest = new string('a', OpportunityTitle.MaxLength);

        Assert.Equal(longest, OpportunityTitle.TryCreate($" {longest} ").Value?.Value);
        Assert.Equal(
            (null, OpportunityTitle.TooLongMessage),
            OpportunityTitle.TryCreate(longest + "a")
        );
    }

    [Theory]
    [InlineData(" eur ", "EUR")]
    [InlineData("PLN", "PLN")]
    public void Currency_is_euro_or_zloty(string written, string code) =>
        Assert.Equal(code, Currency.TryCreate(written).Value?.Code);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("EURO")]
    [InlineData("USD")]
    [InlineData("GBP")]
    public void Any_other_currency_is_refused(string? value) =>
        Assert.Equal((null, Currency.InvalidMessage), Currency.TryCreate(value));

    [Theory]
    [InlineData("0.01")]
    [InlineData("44400.50")]
    [InlineData("1000000000")]
    public void Estimated_value_is_a_positive_amount(string value) =>
        Assert.Equal(Amount(value), EstimatedValue.TryCreate(Amount(value)).Value?.Amount);

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("10.001")]
    [InlineData("1000000000.01")]
    public void Any_other_estimated_value_is_refused(string? value) =>
        Assert.Equal(
            (null, EstimatedValue.InvalidMessage),
            EstimatedValue.TryCreate(value is null ? null : Amount(value))
        );

    private static decimal Amount(string value) =>
        decimal.Parse(value, CultureInfo.InvariantCulture);
}
