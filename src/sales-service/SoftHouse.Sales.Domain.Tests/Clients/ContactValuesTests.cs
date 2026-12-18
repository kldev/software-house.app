using SoftHouse.Sales.Application;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.Sales.Domain.Tests.Clients;

public sealed class ContactValuesTests
{
    [Fact]
    public void Values_are_trimmed_and_an_empty_field_is_none() =>
        Assert.Equal(
            new ContactValues("Jo Example", "jo@example.com", null),
            ContactValues.Create(" Jo Example ", " jo@example.com ", "  ")
        );

    [Fact]
    public void A_phone_number_alone_is_enough() =>
        Assert.Equal("+1 202 555-0101", ContactValues.Create("Jo", null, "+1 202 555-0101").Phone);

    [Fact]
    public void Somebody_nobody_can_reach_is_refused()
    {
        var thrown = Assert.Throws<ValidationException>(() => ContactValues.Create("", "", null));

        Assert.Equal(
            [ContactName.RequiredMessage, ContactValues.NoWayToReachMessage],
            thrown.Errors
        );
    }

    [Fact]
    public void A_wrong_address_is_reported_once_and_not_also_as_missing()
    {
        var thrown = Assert.Throws<ValidationException>(() =>
            ContactValues.Create(new string('a', ContactName.MaxLength + 1), "jo", "12")
        );

        Assert.Equal(
            [ContactName.TooLongMessage, EmailAddress.InvalidMessage, PhoneNumber.InvalidMessage],
            thrown.Errors
        );
    }

    [Theory]
    [InlineData("jo@example")]
    [InlineData("jo @example.com")]
    [InlineData("Jo <jo@example.com>")]
    [InlineData("jo@example.com, al@example.com")]
    [InlineData("@example.com")]
    public void What_is_not_one_address_is_refused(string value) =>
        Assert.Equal((null, EmailAddress.InvalidMessage), EmailAddress.TryCreate(value));

    [Theory]
    [InlineData("12345")]
    [InlineData("1234567890123456")]
    [InlineData("12+3456789")]
    [InlineData("202 555 0101 ext. 4")]
    public void What_is_not_a_phone_number_is_refused(string value) =>
        Assert.Equal((null, PhoneNumber.InvalidMessage), PhoneNumber.TryCreate(value));

    [Theory]
    [InlineData("(202) 555-0101")]
    [InlineData("+123456789012345")]
    public void Phone_numbers_are_kept_as_written(string value) =>
        Assert.Equal(value, PhoneNumber.TryCreate(value).Value?.Value);
}
