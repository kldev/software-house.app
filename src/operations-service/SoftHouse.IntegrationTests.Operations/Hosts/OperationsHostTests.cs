using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Operations.Hosts;

/// <summary>What every later test of Operations.Api stands on: its one connection pool and its signed-in callers.</summary>
public sealed class OperationsHostTests(OperationsHostFixture fixture)
    : IClassFixture<OperationsHostFixture>
{
    [Fact]
    public void Marten_Wolverine_and_own_sql_share_one_connection_pool() =>
        OneConnectionPool.AssertIn(fixture.Host.Services);

    [Fact]
    public async Task Test_user_is_the_caller_the_host_sees()
    {
        var user = TestUser.With(Roles.ProjectManager, Roles.Developer);
        using var client = fixture.Host.CreateClientFor(user);

        var caller = await client.GetFromJsonAsync<CallerProbe.Caller>(CallerProbe.Path);

        Assert.NotNull(caller);
        Assert.Equal(user.Id, caller.Id);
        Assert.Equal(user.Name, caller.Name);
        Assert.Equal(user.OrganizationId.Value, caller.OrganizationId);
        Assert.Equal(user.Roles, caller.Roles);
    }
}
