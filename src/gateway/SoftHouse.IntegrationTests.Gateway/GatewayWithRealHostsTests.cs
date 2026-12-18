using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;

namespace SoftHouse.IntegrationTests.Gateway;

/// <summary>
/// The gateway and both real hosts, over HTTP: the token the gateway gives out is one the hosts accept. The other
/// gateway tests cannot say that - their hosts are fake.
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
    public async Task Both_hosts_accept_the_gateways_token_and_refuse_anything_else()
    {
        var (token, user) = await SignInAsync(_client, "mia");
        // Signed by a gateway that does not share the hosts' key.
        await using var stranger = _gateway.WithWebHostBuilder(builder =>
            builder.UseSetting("Jwt:SigningKey", "test-only-another-key-0123456789-abcdef")
        );
        var (strangersToken, _) = await SignInAsync(stranger.CreateClient(), "mia");

        foreach (var prefix in new[] { "/api/sales", "/api/delivery", "/api/timesheets" })
        {
            var accepted = await SendAsync(prefix + CallerProbe.Path, token);
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            var caller = await accepted.Content.ReadFromJsonAsync<CallerProbe.Caller>();
            Assert.NotNull(caller);
            Assert.Equal(user.GetProperty("id").GetGuid(), caller.Id);
            Assert.Equal("Mia Manager", caller.Name);
            Assert.Equal(user.GetProperty("organizationId").GetGuid(), caller.OrganizationId);
            Assert.Equal(["Sales", "SalesManager"], caller.Roles);

            foreach (var refused in new[] { null, strangersToken })
                Assert.Equal(
                    HttpStatusCode.Unauthorized,
                    (await SendAsync(prefix + CallerProbe.Path, refused)).StatusCode
                );
        }
    }

    private static async Task<(string Token, JsonElement User)> SignInAsync(
        HttpClient client,
        string userName
    )
    {
        var response = await client.PostAsJsonAsync("/api/auth/token", new { userName });
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (json.GetProperty("accessToken").GetString()!, json.GetProperty("user"));
    }

    private Task<HttpResponseMessage> SendAsync(string path, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }
}
