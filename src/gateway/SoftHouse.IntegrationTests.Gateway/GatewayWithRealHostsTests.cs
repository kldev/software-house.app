using System.Net;
using System.Net.Http.Headers;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Gateway;

/// <summary>
/// The gateway and both real hosts, over HTTP: both check the token that comes through it. The other gateway tests cannot
/// say that - their hosts are fake.
/// </summary>
public sealed class GatewayWithRealHostsTests : IAsyncLifetime
{
    private readonly TestInfrastructure _infrastructure = new();
    private SalesHost _sales = null!;
    private OperationsHost _operations = null!;
    private GatewayFactory _gateway = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _infrastructure.InitializeAsync();
        _sales = new SalesHost(
            await _infrastructure.CreateDatabaseAsync(SalesHost.Database),
            _infrastructure,
            "Testing"
        );
        _operations = new OperationsHost(
            await _infrastructure.CreateDatabaseAsync(OperationsHost.Database),
            _infrastructure,
            "Testing"
        );
        _gateway = new GatewayFactory(_sales.StartOnPort(), _operations.StartOnPort());
        _client = _gateway.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _gateway.DisposeAsync();
        await _sales.DisposeAsync();
        await _operations.DisposeAsync();
        await _infrastructure.DisposeAsync();
    }

    [Fact]
    public async Task Both_hosts_accept_the_providers_token_and_refuse_anything_else()
    {
        var mia = TestUser.With(Roles.Sales, Roles.SalesManager);
        var token = TestIdentityProvider.Token(mia);
        // The same claims, signed by somebody the hosts do not know.
        var strangersToken = TestIdentityProvider.Token(mia, TestIdentityProvider.NewKey());

        foreach (var prefix in new[] { "/api/sales", "/api/delivery", "/api/timesheets" })
        {
            var accepted = await SendAsync(prefix + CallerProbe.Path, token);
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            var caller = await accepted.Content.ReadFromJsonAsync<CallerProbe.Caller>();
            Assert.NotNull(caller);
            Assert.Equal(mia.Id, caller.Id);
            Assert.Equal(mia.Name, caller.Name);
            Assert.Equal(mia.OrganizationId.Value, caller.OrganizationId);
            Assert.Equal(mia.Roles, caller.Roles);

            foreach (var refused in new[] { null, strangersToken })
                Assert.Equal(
                    HttpStatusCode.Unauthorized,
                    (await SendAsync(prefix + CallerProbe.Path, refused)).StatusCode
                );
        }
    }

    private Task<HttpResponseMessage> SendAsync(string path, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }
}
