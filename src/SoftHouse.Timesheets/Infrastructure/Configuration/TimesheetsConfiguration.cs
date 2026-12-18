using Marten;
using SoftHouse.Timesheets.Events;

namespace SoftHouse.Timesheets.Infrastructure.Configuration;

/// <summary>What timesheets put in the store.</summary>
internal static class TimesheetsConfiguration
{
    public static void Configure(StoreOptions options)
    {
        options.Events.AddEventType<TimesheetOpened>();
        options.Events.AddEventType<TimeEntryLogged>();
        options.Events.AddEventType<TimeEntryChanged>();
        options.Events.AddEventType<TimeEntryRemoved>();
    }
}
