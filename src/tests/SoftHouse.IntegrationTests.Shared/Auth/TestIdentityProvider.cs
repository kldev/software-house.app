using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Shared.Auth;

/// <summary>
/// Stands in for Keycloak where only its tokens matter: it signs them, and a host that trusts it has its public key
/// without asking for it over the network. The real Keycloak is in IntegrationTests.Login.
/// </summary>
public static class TestIdentityProvider
{
    public const string Issuer = "https://login.test/realms/softhouse";
    public const string Audience = "softhouse-api";

    private static readonly RsaSecurityKey Key = NewKey();

    public static RsaSecurityKey NewKey() =>
        new(RSA.Create(2048)) { KeyId = Guid.NewGuid().ToString() };

    /// <summary>For a host with <c>Jwt:Authority</c> set to <see cref="Issuer"/>.</summary>
    public static void Trust(IServiceCollection services)
    {
        var description = new OpenIdConnectConfiguration { Issuer = Issuer };
        description.SigningKeys.Add(
            new RsaSecurityKey(Key.Rsa.ExportParameters(false)) { KeyId = Key.KeyId }
        );
        services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, bearer =>
            bearer.ConfigurationManager =
                new StaticConfigurationManager<OpenIdConnectConfiguration>(description)
        );
    }

    public static string Token(TestUser user, SecurityKey? key = null) =>
        Token(
            [
                new Claim(TokenClaims.UserId, user.Id.ToString()),
                new Claim(TokenClaims.Name, user.Name),
                new Claim(TokenClaims.OrganizationId, user.OrganizationId.ToString()),
                .. user.Roles.Select(role => new Claim(TokenClaims.Role, role)),
            ],
            new SigningCredentials(key ?? Key, SecurityAlgorithms.RsaSha256)
        );

    public static string Token(
        IEnumerable<Claim> claims,
        SigningCredentials? credentials = null,
        string issuer = Issuer,
        string audience = Audience,
        DateTime? expires = null
    )
    {
        var expiresAt = expires ?? DateTime.UtcNow.AddMinutes(15);
        return new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                NotBefore = expiresAt.AddMinutes(-30),
                IssuedAt = expiresAt.AddMinutes(-30),
                Expires = expiresAt,
                Subject = new ClaimsIdentity(claims),
                SigningCredentials = credentials
                    ?? new SigningCredentials(Key, SecurityAlgorithms.RsaSha256),
            }
        );
    }
}
