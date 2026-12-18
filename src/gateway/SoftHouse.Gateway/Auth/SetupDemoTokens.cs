using Microsoft.Extensions.Options;
using SoftHouse.Hosting.Users;

namespace SoftHouse.Gateway.Auth;

public static class SetupDemoTokens
{
    /// <summary>
    /// The signing settings (checked at startup - a missing or short key stops the gateway naming the setting) and
    /// the demo users. The endpoints themselves exist only where <c>DemoUsers:TokenEndpointEnabled</c> is true.
    /// </summary>
    public static void AddDemoTokens(
        this IServiceCollection services,
        IConfigurationManager configuration
    )
    {
        services
            .AddOptions<TokenSettings>()
            .BindConfiguration(TokenSettings.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<TokenSettings>, TokenSettingsValidation>();
        services.AddDemoUsersSettings(configuration);
        services.AddSingleton(TimeProvider.System);
    }
}
