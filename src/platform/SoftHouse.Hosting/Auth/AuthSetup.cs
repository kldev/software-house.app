using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.Hosting.Auth;

public static class AuthSetup
{
    /// <summary>
    /// The host checks every token itself - signature, issuer, audience, lifetime - instead of trusting that it came
    /// through the gateway. Every endpoint needs a signed-in user unless it says otherwise (<c>AllowAnonymous</c>):
    /// a new endpoint that forgets its policy is closed, not open.
    /// </summary>
    public static void AddJwtAuthentication(this IServiceCollection services)
    {
        services
            .AddOptions<JwtSettings>()
            .BindConfiguration(JwtSettings.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtSettings>, JwtSettingsValidation>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtSettings>>(
                (bearer, jwt) =>
                {
                    var settings = jwt.Value;
                    bearer.Authority = settings.Authority;
                    if (settings.MetadataAddress.Length > 0)
                        bearer.MetadataAddress = settings.MetadataAddress;
                    bearer.RequireHttpsMetadata = settings.RequireHttps;
                    // Claims keep the names in the token (sub, name, role) - no mapping to WS-* URIs.
                    bearer.MapInboundClaims = false;
                    bearer.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = settings.Authority,
                        ValidateAudience = true,
                        ValidAudience = settings.Audience,
                        ValidateLifetime = true,
                        RequireExpirationTime = true,
                        ClockSkew = settings.ClockSkew,
                        ValidateIssuerSigningKey = true,
                        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                        NameClaimType = TokenClaims.Name,
                        RoleClaimType = TokenClaims.Role,
                    };
                }
            );

        services
            .AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ForbiddenAsProblemDetails>();
    }
}
