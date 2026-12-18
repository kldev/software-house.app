using Microsoft.Extensions.Options;

namespace SoftHouse.Hosting.Auth;

/// <summary>
/// Whose access tokens a host accepts. It knows only the public keys of the identity provider, which it reads from the
/// provider itself, so no host can make a token.
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    /// <summary>The issuer as it is written in the tokens, e.g. <c>https://login.example.com/realms/softhouse</c>.</summary>
    public string Authority { get; set; } = "";

    /// <summary>
    /// Where to read the provider's description from when its public address cannot be reached from here. Empty: from
    /// <see cref="Authority"/>.
    /// </summary>
    public string MetadataAddress { get; set; } = "";

    public string Audience { get; set; } = "softhouse-api";

    /// <summary>False only in development, where the provider runs without HTTPS.</summary>
    public bool RequireHttps { get; set; } = true;

    /// <summary>Tolerance for clocks that differ between the provider and a host.</summary>
    public TimeSpan ClockSkew { get; set; } = TimeSpan.FromSeconds(30);
}

/// <summary>Refuses to start without a provider, naming the setting - not a 401 on every request later.</summary>
internal sealed class JwtSettingsValidation : IValidateOptions<JwtSettings>
{
    public ValidateOptionsResult Validate(string? name, JwtSettings settings)
    {
        var failures = new List<string>();

        if (!IsAddress(settings.Authority, settings.RequireHttps))
            failures.Add(
                $"{JwtSettings.SectionName}:{nameof(JwtSettings.Authority)} must be the absolute https address of the "
                    + "identity provider."
            );
        if (
            settings.MetadataAddress.Length > 0
            && !IsAddress(settings.MetadataAddress, settings.RequireHttps)
        )
            failures.Add(
                $"{JwtSettings.SectionName}:{nameof(JwtSettings.MetadataAddress)} must be an absolute https address."
            );
        if (string.IsNullOrWhiteSpace(settings.Audience))
            failures.Add($"{JwtSettings.SectionName}:{nameof(JwtSettings.Audience)} is required.");

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsAddress(string value, bool requireHttps) =>
        Uri.TryCreate(value, UriKind.Absolute, out var address)
        && (
            address.Scheme == Uri.UriSchemeHttps
            || (!requireHttps && address.Scheme == Uri.UriSchemeHttp)
        );
}
