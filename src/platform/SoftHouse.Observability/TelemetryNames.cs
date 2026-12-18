namespace SoftHouse.Observability;

/// <summary>
/// The activity sources and meters a process listens to. A name missing here is silently absent from every dashboard;
/// a name nothing in the process emits costs nothing.
/// </summary>
public static class TelemetryNames
{
    /// <summary>Handlers, the outbox, RabbitMQ send and receive.</summary>
    public const string Wolverine = "Wolverine";

    /// <summary>Wolverine names its meter <c>Wolverine:&lt;service name&gt;</c>.</summary>
    public const string WolverineMeters = "Wolverine*";

    /// <summary>Sessions, appended events, the progress of async projections.</summary>
    public const string Marten = "Marten";

    /// <summary>Commands (traces) and the connection pool (metrics).</summary>
    public const string Npgsql = "Npgsql";

    /// <summary>Forwarding in the gateway.</summary>
    public const string Yarp = "Yarp.ReverseProxy";

    /// <summary>CPU, memory, GC, thread pool.</summary>
    public const string Runtime = "System.Runtime";
}
