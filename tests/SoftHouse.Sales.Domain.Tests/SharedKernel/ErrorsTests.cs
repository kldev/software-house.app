using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Validation;

namespace SoftHouse.Sales.Domain.Tests.SharedKernel;

public sealed class ErrorsTests
{
    [Fact]
    public void Every_error_is_thrown_at_once_in_order()
    {
        var errors = new Errors();

        errors.Take<string>((null, "Title is required."));
        errors.Take<string>(("fine", null));
        errors.Require(false, "End cannot be before start.");

        var thrown = Assert.Throws<ValidationException>(errors.ThrowIfAny);
        Assert.Equal(["Title is required.", "End cannot be before start."], thrown.Errors);
    }

    [Fact]
    public void Valid_values_pass_through()
    {
        var errors = new Errors();

        var value = errors.Take<string>(("fine", null));
        errors.Require(true, "never");
        errors.ThrowIfAny();

        Assert.Equal("fine", value);
        Assert.Empty(errors.Messages);
    }

    [Fact]
    public void A_factory_that_returns_neither_value_nor_error_is_a_bug_not_a_null() =>
        Assert.Throws<InvalidOperationException>(() => new Errors().Take<string>((null, null)));
}
