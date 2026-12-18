using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Infrastructure.Configuration;
using SoftHouse.People.Infrastructure.Keycloak;
using SoftHouse.People.Infrastructure.Query;
using SoftHouse.SharedKernel.Snapshots;
using Wolverine;

namespace SoftHouse.People;

/// <summary>
/// The People module as its host sees it: the organizations and who works in them. Signing in is the identity provider's;
/// the module opens the accounts there and keeps them the same as its people. The module does not know which host runs it.
/// </summary>
public static class PeopleModule
{
    /// <summary>The module's documents live in this schema of the host's database.</summary>
    public const string Schema = "people";

    public static void AddPeopleModule(this IServiceCollection services)
    {
        services.AddScoped<IUserSnapshotRepository, UserSnapshots>();
        services.AddScoped<IPeopleQueries, PeopleQueries>();

        services
            .AddOptions<AccountsSettings>()
            .BindConfiguration(AccountsSettings.SectionName)
            .PostConfigure<IConfiguration>(
                (settings, configuration) =>
                {
                    if (settings.Authority.Length == 0)
                        settings.Authority = configuration["Jwt:Authority"] ?? "";
                }
            )
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AccountsSettings>, AccountsSettingsValidation>();
        services.AddHttpClient(KeycloakAccounts.HttpClientName, client =>
            client.Timeout = TimeSpan.FromSeconds(10)
        );
        services.AddSingleton<IAccounts, KeycloakAccounts>();
    }

    public static void ConfigureMarten(StoreOptions options) =>
        PeopleConfiguration.Configure(options);

    public static void ConfigureWolverine(WolverineOptions options) =>
        options.Discovery.IncludeAssembly(typeof(PeopleModule).Assembly);
}
