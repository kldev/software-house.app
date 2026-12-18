using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Sales.Auth;

/// <summary>
/// The host checks a real HS256 token itself - signature, issuer, audience, lifetime - and closes every endpoint that
/// does not open itself. No database: the shared auth setup on a TestServer.
/// </summary>
public sealed class JwtValidationTests
{
    // Test-only values, 32+ bytes.
    private const string SigningKey = "test-only-signing-key-0123456789-abcdef";
    private const string OtherKey = "test-only-another-key-0123456789-abcdef";
    private const string Issuer = "softhouse-gateway";
    private const string Audience = "softhouse-api";

    private const string Organization = "7a1d4c52-0e6b-4f39-8d27-5b9c3e1f6a08";

    private static readonly Guid UserId = Guid.Parse("3f6c2a9e-5b1d-4e7a-8c40-9d2b7e1f0a55");

    [Fact]
    public async Task Valid_token_reaches_the_endpoint_with_its_claims()
    {
        await using var app = await StartAsync();

        var response = await SendAsync(app, "/me", Token(roles: [Roles.Sales]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(UserId.ToString(), me.GetProperty("id").GetString());
        Assert.Equal("Dana Demo", me.GetProperty("name").GetString());
        Assert.Equal(
            [Roles.Sales],
            me.GetProperty("roles").EnumerateArray().Select(x => x.GetString())
        );
    }

    [Fact]
    public async Task Caller_and_organization_come_from_the_token()
    {
        await using var app = await StartAsync();

        var response = await SendAsync(app, "/caller", Token());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var caller = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(UserId, caller.GetProperty("user").GetProperty("id").GetGuid());
        Assert.Equal(
            "Dana Demo",
            caller.GetProperty("user").GetProperty("displayName").GetString()
        );
        Assert.Equal(Organization, caller.GetProperty("organizationId").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Token_without_a_usable_organization_is_401(string? organization)
    {
        await using var app = await StartAsync();

        var response = await SendAsync(app, "/caller", Token(organization: organization));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            AppUserAuthenticated.IncompleteTokenMessage,
            problem.GetProperty("detail").GetString()
        );
    }

    [Fact]
    public async Task No_token_is_a_bare_401()
    {
        await using var app = await StartAsync();

        var response = await SendAsync(app, "/me", token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_401()
    {
        await using var app = await StartAsync();

        var response = await SendAsync(app, "/me", Token(key: OtherKey));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_is_401()
    {
        await using var app = await StartAsync();

        var response = await SendAsync(app, "/me", Token(expires: DateTime.UtcNow.AddMinutes(-5)));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("someone-else", Audience)]
    [InlineData(Issuer, "another-api")]
    public async Task Token_for_another_issuer_or_audience_is_401(string issuer, string audience)
    {
        await using var app = await StartAsync();

        var response = await SendAsync(app, "/me", Token(issuer: issuer, audience: audience));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Unsigned_token_is_401()
    {
        await using var app = await StartAsync();
        var unsigned = new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = Issuer,
                Audience = Audience,
                Expires = DateTime.UtcNow.AddMinutes(5),
                Subject = new ClaimsIdentity([new Claim(TokenClaims.UserId, UserId.ToString())]),
            }
        );

        var response = await SendAsync(app, "/me", unsigned);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Missing_role_is_403_as_problem_details()
    {
        await using var app = await StartAsync();

        var response = await SendAsync(app, "/managers-only", Token(roles: [Roles.Sales]));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(403, problem.GetProperty("status").GetInt32());
        Assert.Equal("Forbidden", problem.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Required_role_passes()
    {
        await using var app = await StartAsync();

        var response = await SendAsync(
            app,
            "/managers-only",
            Token(roles: [Roles.Sales, Roles.SalesManager])
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Endpoint_that_opens_itself_needs_no_token()
    {
        await using var app = await StartAsync();

        var response = await SendAsync(app, "/open", token: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short-for-hs256")]
    public async Task Short_or_missing_key_stops_the_start(string key)
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => StartAsync(key));

        Assert.Contains("Jwt:SigningKey must be at least 32 bytes", exception.Message);
    }

    private static async Task<WebApplication> StartAsync(string signingKey = SigningKey)
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Testing" }
        );
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Jwt:SigningKey"] = signingKey }
        );
        builder.Services.AddGlobalExceptionHandler();
        builder.Services.AddJwtAuthentication();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/me", (ClaimsPrincipal user) =>
            new
            {
                id = user.FindFirstValue(TokenClaims.UserId),
                name = user.Identity?.Name,
                roles = user.FindAll(TokenClaims.Role).Select(c => c.Value),
            }
        );
        app.MapGet("/caller", (ClaimsPrincipal user) => AppUserAuthenticated.From(user));
        app.MapGet("/managers-only", () => "ok")
            .RequireAuthorization(p => p.RequireRole(Roles.SalesManager));
        app.MapGet("/open", () => "ok").AllowAnonymous();

        await app.StartAsync();
        return app;
    }

    private static string Token(
        string key = SigningKey,
        string issuer = Issuer,
        string audience = Audience,
        DateTime? expires = null,
        string[]? roles = null,
        string? organization = Organization
    )
    {
        var expiresAt = expires ?? DateTime.UtcNow.AddMinutes(15);
        var claims = new List<Claim>
        {
            new(TokenClaims.UserId, UserId.ToString()),
            new(TokenClaims.Name, "Dana Demo"),
        };
        if (organization is not null)
            claims.Add(new Claim(TokenClaims.OrganizationId, organization));
        claims.AddRange((roles ?? [Roles.Sales]).Select(role => new Claim(TokenClaims.Role, role)));

        return new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                NotBefore = expiresAt.AddMinutes(-30),
                IssuedAt = expiresAt.AddMinutes(-30),
                Expires = expiresAt,
                Subject = new ClaimsIdentity(claims),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                    SecurityAlgorithms.HmacSha256
                ),
            }
        );
    }

    private static Task<HttpResponseMessage> SendAsync(
        WebApplication app,
        string path,
        string? token
    )
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return app.GetTestClient().SendAsync(request);
    }
}
