using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace SoftHouse.Gateway.Auth;

/// <summary>
/// The gateway signs demo tokens with the same shared HS256 key both hosts check them with (<c>Jwt__SigningKey</c>,
/// one value for all three). The section and its rules match the hosts' <c>JwtSettings</c>; the gateway reads it on
/// its own because it references no project of the domain.
/// </summary>
public sealed class TokenSettings
{
    public const string SectionName = "Jwt";
    public const int MinimumKeyBytes = 32;

    public string Issuer { get; set; } = "softhouse-gateway";

    public string Audience { get; set; } = "softhouse-api";

    public string SigningKey { get; set; } = "";

    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(8);

    public SigningCredentials SigningCredentials =>
        new(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
            SecurityAlgorithms.HmacSha256
        );
}

internal sealed class TokenSettingsValidation : IValidateOptions<TokenSettings>
{
    public ValidateOptionsResult Validate(string? name, TokenSettings settings)
    {
        var failures = new List<string>();
        if (Encoding.UTF8.GetByteCount(settings.SigningKey) < TokenSettings.MinimumKeyBytes)
            failures.Add(
                $"{TokenSettings.SectionName}:{nameof(TokenSettings.SigningKey)} must be at least "
                    + $"{TokenSettings.MinimumKeyBytes} bytes (HS256)."
            );
        if (
            string.IsNullOrWhiteSpace(settings.Issuer)
            || string.IsNullOrWhiteSpace(settings.Audience)
        )
            failures.Add($"{TokenSettings.SectionName}:Issuer and Audience are required.");
        if (settings.Lifetime <= TimeSpan.Zero)
            failures.Add(
                $"{TokenSettings.SectionName}:{nameof(TokenSettings.Lifetime)} must be positive."
            );
        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
