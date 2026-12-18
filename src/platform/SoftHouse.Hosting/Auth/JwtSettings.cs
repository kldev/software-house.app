using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace SoftHouse.Hosting.Auth;

/// <summary>
/// One shared HS256 key: the gateway signs demo tokens with it, each host checks them with it. No key pairs, no
/// JWKS, no rotation - a demo login, not a production identity provider.
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    /// <summary>HS256 needs a key of at least 256 bits.</summary>
    public const int MinimumKeyBytes = 32;

    public string Issuer { get; set; } = "softhouse-gateway";

    public string Audience { get; set; } = "softhouse-api";

    /// <summary>The same value for the gateway and both hosts (<c>Jwt__SigningKey</c>). No default: never in code.</summary>
    public string SigningKey { get; set; } = "";

    /// <summary>Tolerance for clocks that differ between the gateway and a host.</summary>
    public TimeSpan ClockSkew { get; set; } = TimeSpan.FromSeconds(30);

    public SymmetricSecurityKey SecurityKey => new(Encoding.UTF8.GetBytes(SigningKey));
}

/// <summary>Refuses to start with a missing or short key, naming the setting - not a 401 on every request later.</summary>
internal sealed class JwtSettingsValidation : IValidateOptions<JwtSettings>
{
    public ValidateOptionsResult Validate(string? name, JwtSettings settings)
    {
        var failures = new List<string>();

        if (Encoding.UTF8.GetByteCount(settings.SigningKey) < JwtSettings.MinimumKeyBytes)
            failures.Add(
                $"{JwtSettings.SectionName}:{nameof(JwtSettings.SigningKey)} must be at least "
                    + $"{JwtSettings.MinimumKeyBytes} bytes (HS256)."
            );
        if (string.IsNullOrWhiteSpace(settings.Issuer))
            failures.Add($"{JwtSettings.SectionName}:{nameof(JwtSettings.Issuer)} is required.");
        if (string.IsNullOrWhiteSpace(settings.Audience))
            failures.Add($"{JwtSettings.SectionName}:{nameof(JwtSettings.Audience)} is required.");

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
