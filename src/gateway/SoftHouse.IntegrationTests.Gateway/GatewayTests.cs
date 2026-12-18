using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Gateway;

/// <summary>
/// The gateway with its real configuration in front of two fake hosts that check tokens the way the real hosts do:
/// routes, forwarded headers, and the gateway's own errors.
/// </summary>
public sealed class GatewayTests : IAsyncLifetime
{
    private FakeHost _sales = null!;
    private FakeHost _operations = null!;
    private GatewayFactory _gateway = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _sales = await FakeHost.StartAsync("sales");
        _operations = await FakeHost.StartAsync("operations");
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
    [InlineData("/api/sales/reports/funnel", "sales")]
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
    public async Task Host_decides_access_and_its_answer_passes_through()
    {
        var noToken = await SendAsync("/api/sales/me", token: null);
        var missingRole = await SendAsync("/api/sales/managers-only", SalespersonsToken());
        var manager = await SendAsync(
            "/api/sales/managers-only",
            TestIdentityProvider.Token(TestUser.With(Roles.SalesManager))
        );

        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, missingRole.StatusCode);
        Assert.Equal(HttpStatusCode.OK, manager.StatusCode);
        Assert.Equal(
            "application/problem+json",
            missingRole.Content.Headers.ContentType?.MediaType
        );
    }

    [Fact]
    public async Task Authorization_trace_and_correlation_headers_reach_the_host()
    {
        using var listener = ListenToAllActivities();
        var token = SalespersonsToken();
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
    public async Task Hosts_openapi_documents_come_through_the_gateway_under_its_own_address()
    {
        var sales = await GetJsonAsync("/openapi/sales.json");
        var operations = await GetJsonAsync("/openapi/operations.json");

        Assert.Equal("sales", sales.GetProperty("service").GetString());
        Assert.Equal("operations", operations.GetProperty("service").GetString());
        // The host sees the gateway's Host, so the document's server URL points at the gateway.
        Assert.Equal(_client.BaseAddress!.Authority, sales.GetProperty("host").GetString());
    }

    private static string SalespersonsToken() =>
        TestIdentityProvider.Token(TestUser.With(Roles.Sales));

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
            Sample = (ref _) => ActivitySamplingResult.AllData,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }
}
