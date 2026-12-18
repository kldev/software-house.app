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
        errors.Take(("fine", null));
        errors.Require(false, "End cannot be before start.");

        var thrown = Assert.Throws<ValidationException>(errors.ThrowIfAny);
        Assert.Equal(["Title is required.", "End cannot be before start."], thrown.Errors);
    }

    [Fact]
    public void An_error_with_a_field_is_also_under_its_name_as_json_writes_it()
    {
        var errors = new Errors();

        errors.Take<string>((null, "Tax ID is wrong."), "TaxId");
        errors.Require(false, "Hours are wrong.", "Lines[0].WorkHours");
        errors.Require(false, "Hours are too many.", "Lines[0].WorkHours");
        errors.Require(false, "The whole is wrong.");

        var thrown = Assert.Throws<ValidationException>(errors.ThrowIfAny);
        Assert.Equal(4, thrown.Errors.Count);
        Assert.NotNull(thrown.FieldErrors);
        Assert.Equal(["taxId", "lines[0].workHours"], thrown.FieldErrors.Keys);
        Assert.Equal(
            ["Hours are wrong.", "Hours are too many."],
            thrown.FieldErrors["lines[0].workHours"]
        );
    }

    [Fact]
    public void Valid_values_pass_through()
    {
        var errors = new Errors();

        var value = errors.Take(("fine", null));
        errors.Require(true, "never");
        errors.ThrowIfAny();

        Assert.Equal("fine", value);
        Assert.Empty(errors.Messages);
    }

    [Fact]
    public void A_factory_that_returns_neither_value_nor_error_is_a_bug_not_a_null() =>
        Assert.Throws<InvalidOperationException>(() => new Errors().Take<string>((null, null)));
}
