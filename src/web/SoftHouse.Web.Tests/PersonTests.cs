using System.Security.Claims;
using SoftHouse.Web.Common;
using SoftHouse.Web.Components.Layout;
using SoftHouse.Web.Session;

namespace SoftHouse.Web.Tests;

public sealed class PersonTests
{
    [Fact]
    public void Roles_the_provider_gives_to_everybody_are_left_out()
    {
        var person = SignedIn("default-roles-softhouse", "ProjectManager", "offline_access");

        Assert.Equal("Project manager", person.RoleNames);
    }

    [Fact]
    public void Only_an_administrator_finds_the_people_in_the_menu()
    {
        Assert.Contains(Menu.For(SignedIn("OrganizationAdmin")), item => item.Href == "people");
        Assert.DoesNotContain(
            Menu.For(SignedIn("Sales", "SalesManager", "ProjectManager", "Developer")),
            item => item.Href == "people"
        );
    }

    private static Person SignedIn(params string[] roles) =>
        Person.From(
            new ClaimsPrincipal(
                new ClaimsIdentity(roles.Select(role => new Claim(SessionClaims.Role, role)))
            )
        );
}
