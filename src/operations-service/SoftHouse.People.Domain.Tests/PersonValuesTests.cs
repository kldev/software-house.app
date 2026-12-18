using SoftHouse.People.Application;
using SoftHouse.People.Domain.ValueObjects;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.People.Domain.Tests;

public sealed class PersonValuesTests
{
    [Fact]
    public void Spaces_around_are_dropped_and_a_role_counts_once()
    {
        var id = Guid.NewGuid();

        var person = PersonValues.Create(
            id,
            " Ada Example ",
            " ada@example.com ",
            [Roles.Developer, Roles.Sales, Roles.Developer]
        );

        Assert.Equal(
            (id, "Ada Example", "ada@example.com"),
            (person.Id, person.DisplayName, person.Email)
        );
        Assert.Equal([Roles.Developer, Roles.Sales], person.Roles);
    }

    [Fact]
    public void Everything_that_is_wrong_is_said_at_once()
    {
        var thrown = Assert.Throws<ValidationException>(() =>
            PersonValues.Create(Guid.Empty, " ", "ada", null)
        );

        Assert.Equal(
            [
                PersonValues.IdRequiredMessage,
                PersonName.RequiredMessage,
                EmailAddress.InvalidMessage,
                PersonValues.RolesRequiredMessage,
            ],
            thrown.Errors
        );
        // The id comes from the address, not from a field.
        Assert.Equal(["displayName", "email", "roles"], thrown.FieldErrors?.Keys);
    }

    [Theory]
    [InlineData("Boss")]
    [InlineData("developer")]
    public void Only_roles_the_system_knows(string role)
    {
        var thrown = Assert.Throws<ValidationException>(() =>
            PersonValues.Create(Guid.NewGuid(), "Ada Example", "ada@example.com", [role])
        );

        Assert.Equal([PersonValues.UnknownRoleMessage], thrown.Errors);
    }

    [Fact]
    public void Names_have_a_limit()
    {
        Assert.Equal(
            (null, PersonName.TooLongMessage),
            PersonName.TryCreate(new string('a', PersonName.MaxLength + 1))
        );
        Assert.Equal(
            (null, OrganizationName.TooLongMessage),
            OrganizationName.TryCreate(new string('a', OrganizationName.MaxLength + 1))
        );
        Assert.Equal((null, OrganizationName.RequiredMessage), OrganizationName.TryCreate(null));
    }
}
