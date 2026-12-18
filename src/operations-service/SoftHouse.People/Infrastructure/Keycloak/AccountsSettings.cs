using Microsoft.Extensions.Options;

namespace SoftHouse.People.Infrastructure.Keycloak;

/// <summary>With what this system opens and changes accounts in Keycloak.</summary>
public sealed class AccountsSettings
{
    public const string SectionName = "Accounts";

    /// <summary>The realm, e.g. <c>https://login.example.com/realms/softhouse</c>. Empty: the one that signs the tokens, <c>Jwt:Authority</c>.</summary>
    public string Authority { get; set; } = "";

    /// <summary>A client with a service account that may only manage users, see the realm file.</summary>
    public string ClientId { get; set; } = "softhouse-accounts";

    /// <summary>Empty: accounts are not managed here, somebody opens them at the provider.</summary>
    public string ClientSecret { get; set; } = "";

    public bool AreManaged => ClientSecret.Length > 0;
}

/// <summary>A wrong address is named when the host starts, not when the first person is added.</summary>
internal sealed class AccountsSettingsValidation : IValidateOptions<AccountsSettings>
{
    public ValidateOptionsResult Validate(string? name, AccountsSettings settings)
    {
        if (!settings.AreManaged)
            return ValidateOptionsResult.Success;
        if (string.IsNullOrWhiteSpace(settings.ClientId))
            return ValidateOptionsResult.Fail(
                $"{AccountsSettings.SectionName}:{nameof(AccountsSettings.ClientId)} is required."
            );
        return
            Uri.TryCreate(settings.Authority, UriKind.Absolute, out var address)
            && address.AbsolutePath.Contains(KeycloakAccounts.Realms, StringComparison.Ordinal)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{AccountsSettings.SectionName}:{nameof(AccountsSettings.Authority)} must be the address of a realm in "
                    + "Keycloak, .../realms/<name>. For another provider leave the client secret empty."
            );
    }
}
