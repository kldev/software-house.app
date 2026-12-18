using Marten;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.People.Infrastructure.Configuration;
using SoftHouse.People.Infrastructure.Query;
using SoftHouse.SharedKernel.Snapshots;
using Wolverine;

namespace SoftHouse.People;

/// <summary>
/// The People module as its host sees it: the organizations and who works in them. Signing in is not here, that is the
/// identity provider's; a person has the same id in both. The module does not know which host runs it.
/// </summary>
public static class PeopleModule
{
    /// <summary>The module's documents live in this schema of the host's database.</summary>
    public const string Schema = "people";

    public static void AddPeopleModule(this IServiceCollection services) =>
        services.AddScoped<IUserSnapshotRepository, UserSnapshots>();

    public static void ConfigureMarten(StoreOptions options) =>
        PeopleConfiguration.Configure(options);

    public static void ConfigureWolverine(WolverineOptions options) =>
        options.Discovery.IncludeAssembly(typeof(PeopleModule).Assembly);
}
