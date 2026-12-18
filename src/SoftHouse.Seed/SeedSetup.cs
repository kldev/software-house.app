using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Seed;

/// <summary>
/// Demo data, played as a story: Sales plays the salespeople with its own commands, and then hands the story
/// over the broker to Operations (<see cref="DemoSalesWon"/>), which plays the project manager and the team with its own.
/// </summary>
public static class SeedSetup
{
    /// <summary>Off by default, so a deployment that forgets the setting cannot be filled with demo data.</summary>
    public const string EnabledKey = "Seed:Enabled";

    public static bool IsSeedEnabled(this IConfiguration configuration) =>
        configuration.GetValue<bool>(EnabledKey);

    /// <summary>Replaces the host's clock, so call it after the host has registered its own.</summary>
    public static void AddSeedClock(this IServiceCollection services) =>
        services.Replace(ServiceDescriptor.Singleton<IClock, SeedClock>());
}
