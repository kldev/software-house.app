using Marten;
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

    public static void ConfigureMarten(StoreOptions options)
    {
        // Documents, projections and event types of the module come with its first aggregate.
    }

    public static void ConfigureWolverine(WolverineOptions options) =>
        options.Discovery.IncludeAssembly(typeof(TimesheetsModule).Assembly);
}
