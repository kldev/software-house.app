using JasperFx.Events.Projections;
using Marten;
using Marten.EntityFrameworkCore;
using SoftHouse.Timesheets.Events;
using SoftHouse.Timesheets.Projections;

namespace SoftHouse.Timesheets.Infrastructure.Configuration;

/// <summary>What timesheets put in the store. Every index starts with the organization.</summary>
internal static class TimesheetsConfiguration
{
    public static void Configure(StoreOptions options)
    {
        options.Events.AddEventType<TimesheetOpened>();
        options.Events.AddEventType<TimeEntryLogged>();
        options.Events.AddEventType<TimeEntryChanged>();
        options.Events.AddEventType<TimeEntryRemoved>();
        options.Events.AddEventType<TimesheetSubmitted>();
        options.Events.AddEventType<ProjectHoursApproved>();
        options.Events.AddEventType<TimesheetFullyApproved>();
        options.Events.AddEventType<TimesheetRejected>();
        options.Events.AddEventType<TimesheetCorrectionStarted>();

        options.Projections.Snapshot<SubmittedTimesheet>(SnapshotLifecycle.Async);
        options
            .Schema.For<SubmittedTimesheet>()
            .DatabaseSchemaName(TimesheetsModule.Schema)
            .Index(t => new { t.OrganizationId, t.SubmittedAt });

        options.Add(new PersonMonthProjection(), ProjectionLifecycle.Async);
    }
}
