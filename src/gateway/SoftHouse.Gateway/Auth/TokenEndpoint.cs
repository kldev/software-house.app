using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SoftHouse.Hosting.Users;

namespace SoftHouse.Gateway.Auth;

// ReSharper disable once ClassNeverInstantiated.Global - created from the request body
public sealed record TokenRequest(string UserName);

public sealed record TokenUser(
    Guid Id,
    string UserName,
    string DisplayName,
    string Email,
    string[] Roles,
    Guid OrganizationId,
    string OrganizationName
);

public sealed record TokenResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    TokenUser User
);

public static class TokenEndpoint
{
    /// <summary>
    /// <c>POST /api/auth/token</c> and <c>GET /api/auth/demo-users</c> - a demo login, not a production one: whoever
    /// can call it gets a token for any listed user. Mapped only when <c>DemoUsers:TokenEndpointEnabled</c> is true.
    /// </summary>
    public static void MapDemoTokenEndpoints(this WebApplication app)
    {
        if (
            !app
                .Services.GetRequiredService<IOptions<DemoUsersSettings>>()
                .Value.TokenEndpointEnabled
        )
            return;

        var auth = app.MapGroup("/api/auth").WithTags("Demo auth");

        auth.MapGet("/demo-users", (IOptions<DemoUsersSettings> users) =>
                users.Value.Users.Select(user => ToUser(user, users.Value))
            )
            .WithName("ListDemoUsers")
            .WithSummary("Demo users a token can be issued for");

        auth.MapPost("/token", IssueToken)
            .WithName("IssueDemoToken")
            .WithSummary("Issue a demo token for one of the demo users")
            .Produces<TokenResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
    }

    private static IResult IssueToken(
        TokenRequest request,
        IOptions<DemoUsersSettings> users,
        IOptions<TokenSettings> token,
        TimeProvider time
    )
    {
        var user = users.Value.Users.FirstOrDefault(u =>
            string.Equals(u.UserName, request.UserName, StringComparison.OrdinalIgnoreCase)
        );
        if (user is null)
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Unknown demo user",
                detail: $"Use one of: {string.Join(", ", users.Value.Users.Select(u => u.UserName))}."
            );

        var settings = token.Value;
        var now = time.GetUtcNow().UtcDateTime;
        List<Claim> claims =
        [
            // The names the hosts read (SharedKernel.Security.TokenClaims): sub, name, email, org, role.
            new("sub", user.Id.ToString()),
            new("name", user.DisplayName),
            new("email", user.Email),
            new("org", user.OrganizationId.ToString()),
            .. user.Roles.Select(role => new Claim("role", role)),
        ];

        var accessToken = new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = settings.Issuer,
                Audience = settings.Audience,
                IssuedAt = now,
                NotBefore = now,
                Expires = now + settings.Lifetime,
                Subject = new ClaimsIdentity(claims),
                SigningCredentials = settings.SigningCredentials,
            }
        );

        return TypedResults.Ok(
            new TokenResponse(
                accessToken,
                "Bearer",
                (int)settings.Lifetime.TotalSeconds,
                ToUser(user, users.Value)
            )
        );
    }

    private static TokenUser ToUser(DemoUser user, DemoUsersSettings settings) =>
        new(
            user.Id,
            user.UserName,
            user.DisplayName,
            user.Email,
            user.Roles,
            user.OrganizationId,
            settings.Organizations.Single(o => o.Id == user.OrganizationId).Name
        );
}
