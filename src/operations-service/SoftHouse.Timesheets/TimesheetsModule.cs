using Marten;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SoftHouse.Reports.ReadModel;
using SoftHouse.Timesheets.Application.Port;
using SoftHouse.Timesheets.Infrastructure.Configuration;
using SoftHouse.Timesheets.Infrastructure.Query;
using Wolverine;

namespace SoftHouse.Timesheets;

/// <summary>
/// The Timesheets module as its host sees it: what it puts in the host's store and what it adds to the host's messaging.
/// The module does not know which host runs it.
/// </summary>
public static class TimesheetsModule
{
    /// <summary>The module's documents live in this schema of the host's database.</summary>
    public const string Schema = "timesheets";

    public static void AddTimesheetsModule(this IServiceCollection services)
    {
        services.AddScoped<ITimesheetQueries, TimesheetQueries>();
        services.AddScoped<IPersonHoursReport, PersonHoursReport>();
        // On the host's pool, not on one of its own.
        services.AddDbContext<PersonMonthDbContext>(
            (provider, options) =>
                options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>())
        );
    }

    public static void ConfigureMarten(StoreOptions options) =>
        TimesheetsConfiguration.Configure(options);

    public static void ConfigureWolverine(WolverineOptions options) =>
        options.Discovery.IncludeAssembly(typeof(TimesheetsModule).Assembly);
}
