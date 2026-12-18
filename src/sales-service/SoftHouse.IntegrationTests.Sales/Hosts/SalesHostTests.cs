using System.Net;
using System.Net.Http.Headers;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Sales.Hosts;

/// <summary>What every later test of Sales.Api stands on: its one connection pool and its signed-in callers.</summary>
public sealed class SalesHostTests(SalesHostFixture fixture) : IClassFixture<SalesHostFixture>
{
    [Fact]
    public void Marten_Wolverine_and_own_sql_share_one_connection_pool() =>
        OneConnectionPool.AssertIn(fixture.Host.Services);

    [Fact]
    public async Task Test_user_is_the_caller_the_host_sees()
    {
        var user = TestUser.With(Roles.Sales, Roles.SalesManager);
        using var client = fixture.Host.CreateClientFor(user);

        var caller = await client.GetFromJsonAsync<CallerProbe.Caller>(CallerProbe.Path);

        Assert.NotNull(caller);
        Assert.Equal(user.Id, caller.Id);
        Assert.Equal(user.Name, caller.Name);
        Assert.Equal(user.OrganizationId.Value, caller.OrganizationId);
        Assert.Equal(user.Roles, caller.Roles);
    }

    [Fact]
    public async Task Without_a_test_user_or_a_token_the_host_refuses()
    {
        using var client = fixture.Host.CreateClient();

        var response = await client.GetAsync(CallerProbe.Path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_token_is_still_checked_by_the_host_even_next_to_a_test_user()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            "not-a-token"
        );

        var response = await client.GetAsync(CallerProbe.Path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
