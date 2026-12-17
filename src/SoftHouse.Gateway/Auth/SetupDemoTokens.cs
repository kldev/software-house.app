using Microsoft.Extensions.Options;

namespace SoftHouse.Gateway.Auth;

public static class SetupDemoTokens
{
    /// <summary>
    /// The signing settings (checked at startup - a missing or short key stops the gateway naming the setting) and
    /// the demo users. The endpoints themselves exist only where <c>DemoUsers:TokenEndpointEnabled</c> is true.
    /// </summary>
    public static void AddDemoTokens(this IServiceCollection services)
    {
        services
            .AddOptions<TokenSettings>()
            .BindConfiguration(TokenSettings.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<TokenSettings>, TokenSettingsValidation>();
        services.AddOptions<DemoUsersSettings>().BindConfiguration(DemoUsersSettings.SectionName);
        services.AddSingleton(TimeProvider.System);
    }
}
