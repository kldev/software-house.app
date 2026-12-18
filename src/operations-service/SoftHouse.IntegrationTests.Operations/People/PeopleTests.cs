using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared.Hosts;

namespace SoftHouse.IntegrationTests.Operations.People;

public sealed class PeopleTests(OperationsHostFixture fixture)
    : IClassFixture<OperationsHostFixture>
{
    private const string Path = "/api/delivery/people";

    [Fact]
    public async Task A_project_manager_sees_the_people_of_their_organization_without_addresses()
    {
        using var client = fixture.Host.CreateClientFor(DemoUsers.Pat);

        var people = await client.GetFromJsonAsync<JsonElement[]>(Path);

        Assert.NotNull(people);
        Assert.Equal(6, people.Length);
        var dev = Assert.Single(people, p => p.GetProperty("id").GetGuid() == DemoUsers.Dev.Id);
        Assert.Equal("Dev Builder", dev.GetProperty("displayName").GetString());
        Assert.Equal(
            "Developer",
            Assert.Single(dev.GetProperty("roles").EnumerateArray()).GetString()
        );
        Assert.False(dev.TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Nobody_else_may_list_them()
    {
        using var client = fixture.Host.CreateClientFor(DemoUsers.Dev);

        var response = await client.GetAsync(Path);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
