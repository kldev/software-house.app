namespace SoftHouse.Web.Session;

/// <summary>The identity provider the web sends people to, and how long a session lasts here.</summary>
public sealed class LoginSettings
{
    public const string SectionName = "Login";

    /// <summary>The issuer as it is written in the tokens, e.g. <c>https://login.example.com/realms/softhouse</c>.</summary>
    public string Authority { get; set; } = "";

    public string ClientId { get; set; } = "softhouse-web";

    public string ClientSecret { get; set; } = "";

    /// <summary>
    /// False only in development, where neither the provider nor the web has HTTPS. Otherwise the cookies are always
    /// <c>Secure</c>, whatever the request looks like behind a proxy.
    /// </summary>
    public bool RequireHttps { get; set; } = true;

    /// <summary>A session that asks the API for nothing this long ends. The provider has its own limit; the shorter wins.</summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromHours(1);

    /// <summary>The longest a session lasts, also when it is used all the time.</summary>
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(10);

    /// <summary>How often an open page checks that its session still exists.</summary>
    public TimeSpan CheckInterval { get; set; } = TimeSpan.FromMinutes(1);

    public static bool HasAuthority(LoginSettings settings) =>
        Uri.TryCreate(settings.Authority, UriKind.Absolute, out var address)
        && (
            address.Scheme == Uri.UriSchemeHttps
            || (!settings.RequireHttps && address.Scheme == Uri.UriSchemeHttp)
        );

    public static bool HasSecret(LoginSettings settings) =>
        !string.IsNullOrWhiteSpace(settings.ClientSecret);

    public static bool HasTimes(LoginSettings settings) =>
        settings.IdleTimeout > TimeSpan.Zero
        && settings.Lifetime > TimeSpan.Zero
        && settings.CheckInterval > TimeSpan.Zero;
}
