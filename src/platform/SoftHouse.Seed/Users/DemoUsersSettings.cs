using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace SoftHouse.Seed.Users;

/// <summary>A fictional company whose people the demo users are.</summary>
// ReSharper disable once ClassNeverInstantiated.Global - created by the configuration binder
public sealed class DemoOrganization
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";
}

/// <summary>A fictional person of the demo. Their account, with the same id, is in Keycloak's realm file.</summary>
// ReSharper disable once ClassNeverInstantiated.Global - created by the configuration binder
public sealed class DemoUser
{
    public Guid Id { get; set; }

    /// <summary>One of <see cref="DemoUsersSettings.Organizations"/>.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The name they sign in with.</summary>
    public string UserName { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Email { get; set; } = "";

    public string[] Roles { get; set; } = [];
}

/// <summary>
/// The people of the demo, from <c>demo-users.json</c> next to each executable: Operations puts them in its database,
/// Sales plays its part of the story with them. Keycloak has the same ones in
/// <c>infrastructure/keycloak/softhouse-realm.json</c>, and a test compares the two.
/// </summary>
public sealed class DemoUsersSettings
{
    public const string SectionName = "DemoUsers";

    public const string FileName = "demo-users.json";

    public List<DemoOrganization> Organizations { get; set; } = [];

    public List<DemoUser> Users { get; set; } = [];
}

public static class DemoUsersConfiguration
{
    public static void AddDemoUsersSettings(
        this IServiceCollection services,
        IConfigurationManager configuration
    )
    {
        var file = new JsonConfigurationSource
        {
            Path = Path.Combine(AppContext.BaseDirectory, DemoUsersSettings.FileName),
            Optional = false,
        };
        file.ResolveFileProvider();
        // First, so appsettings and environment variables still win over the file.
        configuration.Sources.Insert(0, file);

        services
            .AddOptions<DemoUsersSettings>()
            .BindConfiguration(DemoUsersSettings.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<DemoUsersSettings>, DemoUsersSettingsValidation>();
    }
}

/// <summary>A user without an organization would get a token no host accepts: refuse to start instead.</summary>
internal sealed class DemoUsersSettingsValidation : IValidateOptions<DemoUsersSettings>
{
    public ValidateOptionsResult Validate(string? name, DemoUsersSettings settings)
    {
        const string users = $"{DemoUsersSettings.SectionName}:{nameof(DemoUsersSettings.Users)}";
        const string organizations =
            $"{DemoUsersSettings.SectionName}:{nameof(DemoUsersSettings.Organizations)}";
        var failures = new List<string>();

        if (settings.Organizations.Any(o => o.Id == Guid.Empty))
            failures.Add($"{organizations}: every organization needs an Id.");
        if (settings.Organizations.DistinctBy(o => o.Id).Count() != settings.Organizations.Count)
            failures.Add($"{organizations}: an Id is used twice.");
        if (settings.Users.Any(u => u.Id == Guid.Empty))
            failures.Add($"{users}: every user needs an Id.");
        if (settings.Users.DistinctBy(u => u.Id).Count() != settings.Users.Count)
            failures.Add($"{users}: an Id is used twice.");

        failures.AddRange(
            settings
                .Users.Where(u => settings.Organizations.All(o => o.Id != u.OrganizationId))
                .Select(u =>
                    $"{users}: {u.UserName} belongs to no organization of {organizations}."
                )
        );

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
