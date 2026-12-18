using System.Net;
using System.Web;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using SoftHouse.Web.Features.SignIn;

namespace SoftHouse.Web.Tests;

/// <summary>
/// The way to the identity provider, up to its door: no provider and no Redis are running. The whole way is in
/// IntegrationTests.Login.
/// </summary>
public sealed class SignInTests : IAsyncLifetime
{
    private const string Authority = "https://login.test/realms/softhouse";

    private readonly WebApplicationFactory<WebEntryPoint> _web = Web();
    private HttpClient _client = null!;

    public Task InitializeAsync()
    {
        _client = Client(_web);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _web.DisposeAsync();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/opportunities")]
    [InlineData("/auth/sign-in")]
    public async Task A_stranger_is_sent_to_the_identity_provider(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith(Authority + "/auth?", response.Headers.Location!.OriginalString);
        var query = HttpUtility.ParseQueryString(response.Headers.Location.Query);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Null(query["prompt"]);
    }

    [Fact]
    public async Task A_refused_token_makes_the_provider_ask_for_the_password_again()
    {
        var response = await _client.GetAsync("/auth/sign-in?again=true");

        var query = HttpUtility.ParseQueryString(response.Headers.Location!.Query);
        Assert.Equal("login", query["prompt"]);
    }

    [Theory]
    [InlineData("/health/ready")]
    [InlineData("/app.css")]
    [InlineData("/icons.svg")]
    [InlineData("/sign-in-failed")]
    public async Task What_a_stranger_may_need_is_open(string path) =>
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(path)).StatusCode);

    [Fact]
    public async Task Cookies_are_secure_even_when_the_request_looks_like_plain_http()
    {
        var response = await _client.GetAsync("/");

        var cookies = response.Headers.GetValues("Set-Cookie").ToList();
        Assert.Equal(2, cookies.Count);
        Assert.All(cookies, cookie =>
        {
            Assert.Contains("; secure", cookie);
            Assert.Contains("; httponly", cookie);
            Assert.Contains("; samesite=lax", cookie);
        });
    }

    [Theory]
    [InlineData("10.1.2.3", "https://localhost/signin-oidc")]
    [InlineData("203.0.113.9", "http://localhost/signin-oidc")]
    public async Task Only_a_trusted_proxy_says_that_the_browser_came_over_https(
        string sender,
        string comeBackTo
    )
    {
        await using var web = Web(sender);
        using var client = Client(web);
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var response = await client.GetAsync("/");

        var query = HttpUtility.ParseQueryString(response.Headers.Location!.Query);
        Assert.Equal(comeBackTo, query["redirect_uri"]);
    }

    [Theory]
    [InlineData("Login:Authority", "http://login.test/realms/softhouse", "Login:Authority")]
    [InlineData("Login:ClientSecret", "", "Login:ClientSecret")]
    [InlineData("Web:TrustedProxies", "everybody", "Web:TrustedProxies")]
    public void A_wrong_setting_stops_the_start_and_is_named(
        string setting,
        string value,
        string named
    )
    {
        using var web = _web.WithWebHostBuilder(builder => builder.UseSetting(setting, value));

        var exception = Assert.Throws<OptionsValidationException>(web.CreateClient);

        Assert.Contains(named, exception.Message);
    }

    [Theory]
    [InlineData("/projects?status=Active", "/projects?status=Active")]
    [InlineData(null, "/")]
    [InlineData("https://example.com", "/")]
    [InlineData("//example.com", "/")]
    [InlineData("/\\example.com", "/")]
    [InlineData("/\t/example.com", "/")]
    public void Only_a_path_of_this_application_is_returned_to(
        string? returnUrl,
        string expected
    ) => Assert.Equal(expected, SignInEndpoints.LocalPath(returnUrl));

    private static HttpClient Client(WebApplicationFactory<WebEntryPoint> web) =>
        web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static WebApplicationFactory<WebEntryPoint> Web(string? sender = null) =>
        new WebApplicationFactory<WebEntryPoint>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Web:TrustedProxies", "10.0.0.0/8");
            builder.UseSetting("Login:Authority", Authority);
            builder.UseSetting("Login:ClientSecret", "test-only");
            builder.UseSetting(
                "ConnectionStrings:Redis",
                "127.0.0.1:1,connectTimeout=100,connectRetry=0"
            );
            builder.ConfigureTestServices(services =>
            {
                services.Configure<OpenIdConnectOptions>(
                    OpenIdConnectDefaults.AuthenticationScheme,
                    oidc =>
                        oidc.ConfigurationManager =
                            new StaticConfigurationManager<OpenIdConnectConfiguration>(
                                new OpenIdConnectConfiguration
                                {
                                    Issuer = Authority,
                                    AuthorizationEndpoint = Authority + "/auth",
                                }
                            )
                );
                if (sender is not null)
                    services.AddSingleton<IStartupFilter>(new Sender(IPAddress.Parse(sender)));
            });
        });

    /// <summary>The test server has no network, so it is told where a request comes from.</summary>
    private sealed class Sender(IPAddress address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
            app =>
            {
                app.Use(
                    (context, following) =>
                    {
                        context.Connection.RemoteIpAddress = address;
                        return following(context);
                    }
                );
                next(app);
            };
    }
}
