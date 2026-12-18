using JasperFx.Events;
using JasperFx.OpenTelemetry;
using Marten;

namespace SoftHouse.Hosting.Database;

/// <summary>
/// The event store settings both hosts share. Each host has its own database; inside it the events live in
/// <see cref="EventsSchema"/>, each module's documents in the module's schema and Wolverine's tables in
/// <see cref="MessageStorageSchema"/>. The DbMigrator builds its store from the same method.
/// </summary>
public static class HostStore
{
    private const string EventsSchema = "events";

    /// <summary>Wolverine's inbox, outbox and node tables, next to the store they commit with.</summary>
    public const string MessageStorageSchema = "messages";

    public static void Configure(StoreOptions options)
    {
        options.Events.DatabaseSchemaName = EventsSchema;
        options.Events.StreamIdentity = StreamIdentity.AsGuid;

        // Both change the schema, so the DbMigrator applies them before a release.
        // mt_high_water_skips: every gap the async daemon steps over is recorded - "which projections may have
        // missed an event" has an answer instead of a guess.
        options.Events.EnableAdvancedAsyncTracking = true;
        // mt_events.is_skipped: a poisoned event can be marked as skipped and stops breaking its aggregate and
        // projections; nothing is ever deleted.
        options.Events.EnableEventSkippingInProjectionsOrSubscriptions = true;

        // A span per session and a counter per appended event type, for whoever listens (SoftHouse.Observability).
        options.OpenTelemetry.TrackConnections = TrackLevel.Normal;
        options.OpenTelemetry.TrackEventCounters();
    }
}
