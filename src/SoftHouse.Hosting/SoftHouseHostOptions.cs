using Marten;
using Wolverine;

namespace SoftHouse.Hosting;

/// <summary>
/// What a host adds to the shared setup: its name on the broker and the modules it runs. Modules never know which
/// host they run in - the host passes their Marten and Wolverine configuration here.
/// </summary>
public sealed class SoftHouseHostOptions
{
    /// <summary>The Wolverine service name: queue names and node ownership on the shared broker.</summary>
    public required string ServiceName { get; init; }

    /// <summary>The host's store: every module's documents, projections and event types.</summary>
    public Action<StoreOptions> ConfigureMarten { get; init; } = _ => { };

    /// <summary>The host's messaging: handler discovery, routes, listeners of every module.</summary>
    public Action<WolverineOptions> ConfigureWolverine { get; init; } = _ => { };
}
