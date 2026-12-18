using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Shared.Auth;

/// <summary>
/// Signs a request in as the <see cref="TestUser"/> its headers describe, with the claims the identity provider
/// would put in a token. Only such requests: one with a token is checked by the host's own JWT validation, and one with neither is
/// refused, exactly as outside the tests.
/// </summary>
internal sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private const string SchemeName = "Test";
    private const string TestOrToken = "TestOrToken";

    private const string UserIdHeader = "X-Test-User-Id";
    private const string NameHeader = "X-Test-Name";
    private const string OrganizationHeader = "X-Test-Organization-Id";
    private const string RolesHeader = "X-Test-Roles";

    public static void AddTo(IServiceCollection services) =>
        services
            .AddAuthentication(TestOrToken)
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(SchemeName, null)
            .AddPolicyScheme(TestOrToken, null, policy =>
                policy.ForwardDefaultSelector = context =>
                    context.Request.Headers.ContainsKey(UserIdHeader)
                    && !context.Request.Headers.ContainsKey(HeaderNames.Authorization)
                        ? SchemeName
                        : JwtBearerDefaults.AuthenticationScheme
            );

    public static void SignIn(HttpClient client, TestUser user)
    {
        client.DefaultRequestHeaders.Add(UserIdHeader, user.Id.ToString());
        client.DefaultRequestHeaders.Add(NameHeader, user.Name);
        client.DefaultRequestHeaders.Add(OrganizationHeader, user.OrganizationId.ToString());
        client.DefaultRequestHeaders.Add(RolesHeader, string.Join(',', user.Roles));
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        Claim[] claims =
        [
            new(TokenClaims.UserId, Request.Headers[UserIdHeader].ToString()),
            new(TokenClaims.Name, Request.Headers[NameHeader].ToString()),
            new(TokenClaims.OrganizationId, Request.Headers[OrganizationHeader].ToString()),
            .. Request
                .Headers[RolesHeader]
                .ToString()
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(role => new Claim(TokenClaims.Role, role)),
        ];
        var identity = new ClaimsIdentity(claims, SchemeName, TokenClaims.Name, TokenClaims.Role);

        return Task.FromResult(
            AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)
            )
        );
    }
}
