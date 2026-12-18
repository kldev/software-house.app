using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using SoftHouse.Web.Features.SignIn;

namespace SoftHouse.Web.Tests;

/// <summary>The real application in front of a <see cref="FakeGateway"/>, over HTTP.</summary>
public sealed partial class SignInTests : IAsyncLifetime
{
    private FakeGateway _gateway = null!;
    private WebApplicationFactory<WebEntryPoint> _web = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _gateway = await FakeGateway.StartAsync();
        _web = new WebApplicationFactory<WebEntryPoint>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Web:GatewayAddress", _gateway.Address);
        });
        _client = _web.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }
        );
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _web.DisposeAsync();
        await _gateway.DisposeAsync();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/opportunities")]
    [InlineData("/budgets")]
    public async Task A_page_asks_a_stranger_to_sign_in(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/sign-in", response.Headers.Location!.AbsolutePath);
    }

    [Theory]
    [InlineData("/health/ready")]
    [InlineData("/app.css")]
    [InlineData("/icons.svg")]
    public async Task What_the_sign_in_page_needs_is_open(string path) =>
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(path)).StatusCode);

    [Fact]
    public async Task Signing_in_opens_the_page_that_was_asked_for()
    {
        var response = await SignInAsync("ann", "/opportunities");

        Assert.Equal("/opportunities", response.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/opportunities")).StatusCode);
    }

    [Fact]
    public async Task The_token_stays_out_of_the_reach_of_the_browser()
    {
        var response = await SignInAsync("ann", "/");

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), value =>
            value.StartsWith("softhouse.session=", StringComparison.Ordinal)
        );
        Assert.Contains("httponly", cookie);
        Assert.DoesNotContain(FakeGateway.Token, cookie);
        Assert.DoesNotContain(FakeGateway.Token, await _client.GetStringAsync("/"));
    }

    [Fact]
    public async Task Somebody_unknown_is_not_signed_in()
    {
        var response = await SignInAsync("nobody", "/");

        Assert.Equal("/sign-in?failed=true", response.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, (await _client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task A_form_from_another_site_is_refused()
    {
        var response = await _client.PostAsync(
            SignInEndpoints.PostPath,
            new FormUrlEncodedContent([new("userName", "ann")])
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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

    private async Task<HttpResponseMessage> SignInAsync(string userName, string returnUrl)
    {
        var page = await _client.GetStringAsync("/sign-in");
        return await _client.PostAsync(
            SignInEndpoints.PostPath,
            new FormUrlEncodedContent([
                new("userName", userName),
                new("returnUrl", returnUrl),
                new(
                    "__RequestVerificationToken",
                    AntiforgeryToken().Match(page).Groups["token"].Value
                ),
            ])
        );
    }

    [GeneratedRegex("__RequestVerificationToken\" value=\"(?<token>[^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
