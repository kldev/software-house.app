// ReSharper disable RedundantUsingDirective - implicit in the gateway, which compiles this file too, not in Hosting.
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace SoftHouse.Hosting.Users;

// The gateway compiles this file too (a link in its csproj), because it references neither Hosting nor SharedKernel.
// Internal, so the two copies never meet; and nothing here may use a SharedKernel type.

/// <summary>A fictional company whose people the demo users are.</summary>
// ReSharper disable once ClassNeverInstantiated.Global - created by the configuration binder
internal sealed class DemoOrganization
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";
}

/// <summary>A fictional person the demo token can be issued for. No passwords: this is a demo login.</summary>
// ReSharper disable once ClassNeverInstantiated.Global - created by the configuration binder
internal sealed class DemoUser
{
    public Guid Id { get; set; }

    /// <summary>One of <see cref="DemoUsersSettings.Organizations"/>.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>What the caller asks for: <c>{ "userName": "sam" }</c>.</summary>
    public string UserName { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Email { get; set; } = "";

    public string[] Roles { get; set; } = [];
}

/// <summary>
/// The people of the demo, the same for all three processes: the gateway issues tokens for them, the hosts look them
/// up by id. They come from <c>demo-users.json</c>, copied next to each executable.
/// </summary>
internal sealed class DemoUsersSettings
{
    public const string SectionName = "DemoUsers";

    public const string FileName = "demo-users.json";

    /// <summary>
    /// Read by the gateway only. Off by default: the endpoint exists only where it is switched on (Development and the
    /// compose stack), so a deployment that forgets the setting has no way to mint tokens.
    /// </summary>
    public bool TokenEndpointEnabled { get; set; }

    public List<DemoOrganization> Organizations { get; set; } = [];

    public List<DemoUser> Users { get; set; } = [];
}

internal static class DemoUsersConfiguration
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
