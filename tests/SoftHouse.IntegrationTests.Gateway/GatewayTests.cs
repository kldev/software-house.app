using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.Hosting.Users;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.IntegrationTests.Gateway;

/// <summary>
/// The gateway with its real configuration in front of two fake hosts that check tokens the way the real hosts do:
/// routes, the demo token, forwarded headers, and the gateway's own errors.
/// </summary>
public sealed class GatewayTests : IAsyncLifetime
{
    private FakeHost _sales = null!;
    private FakeHost _operations = null!;
    private GatewayFactory _gateway = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _sales = await FakeHost.StartAsync("sales", GatewayFactory.SigningKey);
        _operations = await FakeHost.StartAsync("operations", GatewayFactory.SigningKey);
        _gateway = new GatewayFactory(_sales.Address, _operations.Address);
        _client = _gateway.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _gateway.DisposeAsync();
        await _sales.DisposeAsync();
        await _operations.DisposeAsync();
    }

    [Theory]
    [InlineData("/api/sales/opportunities", "sales")]
    [InlineData("/api/delivery/projects", "operations")]
    [InlineData("/api/timesheets/months", "operations")]
    [InlineData("/api/reports/project-budget", "operations")]
    public async Task Path_goes_to_the_host_that_owns_it_unchanged(string path, string service)
    {
        var echo = await GetJsonAsync(path);

        Assert.Equal(service, echo.GetProperty("service").GetString());
        Assert.Equal(path, echo.GetProperty("path").GetString());
    }

    [Fact]
    public async Task Demo_token_carries_the_users_roles_and_the_host_accepts_it()
    {
        var token = await TokenAsync("mia");

        var me = await GetJsonAsync("/api/sales/me", token);

        Assert.Equal("Mia Manager", me.GetProperty("name").GetString());
        Assert.Equal(
            ["Sales", "SalesManager"],
            me.GetProperty("roles").EnumerateArray().Select(x => x.GetString())
        );
        Assert.Equal(
            HttpStatusCode.OK,
            (await SendAsync("/api/sales/managers-only", token)).StatusCode
        );
    }

    [Fact]
    public async Task Every_demo_user_is_in_the_hosts_catalogue_and_their_token_names_their_organization()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddUserCatalogue(builder.Configuration);
        await using var host = builder.Build();
        var catalogue = host.Services.GetRequiredService<IUserSnapshotRepository>();

        var users = (await GetJsonAsync("/api/auth/demo-users")).EnumerateArray().ToList();

        Assert.Equal(2, users.Select(OrganizationOf).Distinct().Count());
        foreach (var user in users)
        {
            var known = await catalogue.GetUserAsync(
                user.GetProperty("id").GetGuid(),
                OrganizationId.From(OrganizationOf(user)),
                CancellationToken.None
            );
            Assert.Equal(user.GetProperty("displayName").GetString(), known?.DisplayName);

            var token = await TokenAsync(user.GetProperty("userName").GetString()!);
            var me = await GetJsonAsync("/api/sales/me", token);
            Assert.Equal(OrganizationOf(user), OrganizationOf(me));
        }

        static Guid OrganizationOf(JsonElement json) =>
            json.GetProperty("organizationId").GetGuid();
    }

    [Fact]
    public async Task Host_decides_access_and_its_answer_passes_through()
    {
        var noToken = await SendAsync("/api/sales/me", token: null);
        var missingRole = await SendAsync("/api/sales/managers-only", await TokenAsync("sam"));

        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, missingRole.StatusCode);
        Assert.Equal(
            "application/problem+json",
            missingRole.Content.Headers.ContentType?.MediaType
        );
    }

    [Fact]
    public async Task Authorization_trace_and_correlation_headers_reach_the_host()
    {
        using var listener = ListenToAllActivities();
        var token = await TokenAsync("sam");
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/sales/anything");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Correlation-Id", "corr-42");

        var response = await _client.SendAsync(request);
        var echo = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal($"Bearer {token}", echo.GetProperty("authorization").GetString());
        Assert.Matches(
            "^00-[0-9a-f]{32}-[0-9a-f]{16}-0[0-9a-f]$",
            echo.GetProperty("traceparent").GetString()
        );
        Assert.Equal("corr-42", echo.GetProperty("correlationId").GetString());
        Assert.Equal("corr-42", response.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Fact]
    public async Task Without_a_correlation_id_the_gateway_makes_one()
    {
        var response = await SendAsync("/api/sales/anything", token: null);
        var echo = await response.Content.ReadFromJsonAsync<JsonElement>();

        var generated = response.Headers.GetValues("X-Correlation-Id").Single();
        Assert.False(string.IsNullOrWhiteSpace(generated));
        Assert.Equal(generated, echo.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task Unknown_path_is_404_problem_details()
    {
        var response = await SendAsync("/api/nothing-here", token: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Host_that_is_down_is_502_problem_details_and_the_gateway_is_not_ready()
    {
        await using var gateway = new GatewayFactory(_sales.Address, FakeHost.UnusedAddress());
        using var client = gateway.CreateClient();

        var proxied = await client.GetAsync("/api/delivery/projects");
        var ready = await client.GetAsync("/health/ready");
        var otherHost = await client.GetAsync("/api/sales/opportunities");

        Assert.Equal(HttpStatusCode.BadGateway, proxied.StatusCode);
        Assert.Equal("application/problem+json", proxied.Content.Headers.ContentType?.MediaType);
        var problem = await proxied.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Matches("^[0-9a-f]{32}$", problem.GetProperty("traceId").GetString());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otherHost.StatusCode);
    }

    [Fact]
    public async Task Gateway_is_ready_when_both_hosts_are()
    {
        Assert.Equal(HttpStatusCode.OK, (await SendAsync("/health/ready", token: null)).StatusCode);
    }

    [Fact]
    public async Task Unknown_demo_user_gets_no_token()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/token",
            new { userName = "nobody" }
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Token_endpoint_does_not_exist_unless_switched_on()
    {
        await using var gateway = new GatewayFactory(
            _sales.Address,
            _operations.Address,
            tokenEndpointEnabled: false
        );
        using var client = gateway.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/token", new { userName = "sam" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Hosts_openapi_documents_come_through_the_gateway_under_its_own_address()
    {
        var sales = await GetJsonAsync("/openapi/sales.json");
        var operations = await GetJsonAsync("/openapi/operations.json");

        Assert.Equal("sales", sales.GetProperty("service").GetString());
        Assert.Equal("operations", operations.GetProperty("service").GetString());
        // The host sees the gateway's Host, so the document's server URL points at the gateway.
        Assert.Equal(_client.BaseAddress!.Authority, sales.GetProperty("host").GetString());
    }

    private async Task<string> TokenAsync(string userName)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/token", new { userName });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("accessToken")
            .GetString()!;
    }

    private Task<HttpResponseMessage> SendAsync(string path, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    private async Task<JsonElement> GetJsonAsync(string path, string? token = null)
    {
        var response = await SendAsync(path, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static ActivityListener ListenToAllActivities()
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllData,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }
}
