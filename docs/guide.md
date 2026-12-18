# Guide: how SoftHouse works inside

What the project does, how the database gets its tables, how projections fill them, and where EF Core fits in.
For running it and for the screens, see the [README](../README.md).

- [What the project does](#what-the-project-does)
- [Where the data lives](#where-the-data-lives)
- [From a command to an event](#from-a-command-to-an-event)
- [Projections](#projections)
- [The report tables and EF Core](#the-report-tables-and-ef-core)
- [The database migrator](#the-database-migrator)
- [Recipes](#recipes)

## What the project does

SoftHouse is the backend, with a web front end, of a fictional software house. It follows one story:

1. **Sales** registers a client, opens an opportunity, sends offers and wins or loses it.
2. A won opportunity becomes a project in **Delivery**, with the sold hours as its budget.
3. The team books hours in **Timesheets**. At the end of a month each project's manager approves them.
4. Approved hours use up the budget. At 80% and 100% Sales is told, and a phone call to the client is planned.

| Process | Modules | Database |
|---|---|---|
| `Sales.Api` | Sales | `softhouse_sales` |
| `Operations.Api` | People, Delivery, Timesheets | `softhouse_operations` |

**People** knows the organizations and who works in them, so a project can get a manager and a team. It also keeps their
accounts in Keycloak the same ([how](login.md#where-organizations-and-people-are)).

In front of them are a gateway (YARP) and a web (Blazor), neither with a database. The two services never call each
other over HTTP. They exchange two messages through RabbitMQ: `OpportunityWon` and `ProjectBudgetThresholdReached`.

## Where the data lives

Each service has its own database, divided into schemas:

| Schema | What is in it | Who defines it |
|---|---|---|
| `events` | every event ever stored (`mt_events`), the streams, and how far each projection got | Marten |
| `sales`, `people`, `delivery`, `timesheets` | documents: JSON in a table per type, e.g. `sales.mt_doc_opportunityprojection` | Marten, from our classes |
| `reports` | plain SQL tables with ordinary columns, e.g. `reports.sales_funnel` | our EF Core models |
| `messages` | incoming and outgoing messages (inbox and outbox) | Wolverine |

**The events are the truth.** Lists and reports are made from them and can be made again. The exception is data that
is not an event on purpose: contact people of clients and the people of an organization are plain documents, so a
correction leaves no history and a contact can be deleted for good. They cannot be rebuilt from anything.

## From a command to an event

Winning an opportunity, from [`WinOpportunityHandler`](../src/sales-service/SoftHouse.Sales/Application/WinOpportunity/WinOpportunityHandler.cs):

1. The endpoint sends the command `WinOpportunity`.
2. Wolverine loads the opportunity from its events and calls the handler, a plain static function.
3. The handler checks the rules and returns the event `OpportunityClosedAsWon` and the message `OpportunityWon`.
4. Both are saved **in one transaction**. There is never an event without its message, or the other way round.
5. The message goes to RabbitMQ, and Operations plans the project. A message that arrives twice plans it only once.

The handler changes no list and no report. That is the work of projections.

## Projections

A projection turns events into something convenient to read. There are three ways here:

| | How | Fresh? | Used for |
|---|---|---|---|
| **Built on read** | the events of one stream are replayed on each read | always | the page of one client, opportunity, project or month |
| **Document** | kept in the background as JSON | a moment later | lists with filters and search |
| **Report table** | kept in the background through EF Core | a moment later | reports, also for other tools with plain SQL |

```mermaid
flowchart LR
    command["Command"] --> events[("events.mt_events")]
    events -->|"replayed on read"| details["Page of one thing"]
    events --> daemon["Async daemon"]
    daemon --> documents[("Documents")]
    daemon --> reports[("reports.*")]
    documents --> lists["Lists"]
    reports --> views["Reports"]
```

### The async daemon

The daemon is a background part of Marten that runs inside each service. Every event has a number. For every projection
the daemon remembers the last number it handled, in `events.mt_event_progression`, reads the next events and saves the
result together with the new number.

- **Lists and reports are a moment behind.** After a change, read the page of the one thing to see it at once.
- **With several instances of a service, one runs the projections** (`DaemonMode.HotCold`) and another takes over when
  it stops.
- **An error stops one projection, not the service.** The daemon tries again every few seconds. Until it succeeds, that
  list or report shows old data.
- **`/health/projections`** of a service turns unhealthy, with the name of the projection, when one has events waiting
  and has not moved for 30 seconds. The Aspire dashboard shows it. In production something has to ask for it regularly.

To see how far each projection got:

```sql
select name, last_seq_id, (select max(seq_id) from events.mt_events) as last_event
from events.mt_event_progression;
```

### A document projection

A record with `Create` for the first event and `Apply` for the next ones, shortened from
[`ProjectProjection`](../src/operations-service/SoftHouse.Delivery/Projections/ProjectProjection.cs):

```csharp
public sealed record ProjectProjection(Guid Id, string Name, ProjectStatus Status, decimal UsedHours)
{
    public static ProjectProjection Create(ProjectPlanned @event) => new(...);

    public ProjectProjection Apply(ProjectStarted _) => this with { Status = ProjectStatus.Active };
}
```

It is registered, with its schema and indexes, in the module's configuration:

```csharp
options.Projections.Snapshot<ProjectProjection>(SnapshotLifecycle.Async);
options.Schema.For<ProjectProjection>()
    .DatabaseSchemaName(DeliveryModule.Schema)
    .Index(p => new { p.OrganizationId, p.Status });
```

Marten picks `Apply` by the type of its parameter. Every property needs a public `init` or `set`, because Marten writes
a value it cannot read back without a word.

### All background projections

| Projection | Writes | For |
|---|---|---|
| `ClientProjection` | document in `sales` | list of clients |
| `OpportunityProjection` | document in `sales` | list of opportunities |
| `SalesFunnelProjection` | `reports.sales_funnel` | the sales funnel |
| `ProjectProjection` | document in `delivery` | list of projects |
| `ProjectMembers` | document in `delivery` | finding the projects of a person |
| `ProjectBudgetProjection` | `reports.project_budget`, `project_budget_line` | budgets |
| `SubmittedTimesheet` | document in `timesheets` | months waiting for approval |
| `PersonMonthProjection` | `reports.person_month`, `person_month_project`, `person_month_entry` | people's hours |

## The report tables and EF Core

EF Core has two jobs: it describes the report tables and it reads and writes their rows. **It does not create them, and
there are no EF Core migrations.** Nobody runs `dotnet ef`.

```mermaid
flowchart LR
    context["DbContext<br/>describes the tables"] --> projection["Projection<br/>registered in the store"]
    projection --> store["Marten store"]
    store --> create["Migrator<br/>creates the tables"]
    projection --> rows["Daemon<br/>writes the rows"]
    context --> read["Report<br/>reads the rows"]
```

1. **The table** is an ordinary EF Core model, like
   [`SalesFunnelDbContext`](../src/sales-service/SoftHouse.Sales.Reports.ReadModel/SalesFunnelDbContext.cs):

   ```csharp
   modelBuilder.Entity<SalesFunnelRow>(opportunity =>
   {
       opportunity.ToTable("sales_funnel", "reports");
       opportunity.Property(o => o.Id).ValueGeneratedNever();
       opportunity.HasIndex(o => new { o.OrganizationId, o.OpenedAt });
   });
   ```

2. **The projection** derives from `EfCoreSingleStreamProjection<TRow, Guid, TDbContext>`. Its `ApplyEvent` gets the row
   and one event and returns the changed row. One stream of events is one row, with its child rows.
3. **Registering it** also adds the tables of its `DbContext` to the Marten store:
   `options.Add(new SalesFunnelProjection(), ProjectionLifecycle.Async)`. From then on the migrator creates them.
4. **The report** reads the same `DbContext` with LINQ, like
   [`SalesFunnelReport`](../src/sales-service/SoftHouse.Sales/Infrastructure/Query/SalesFunnelReport.cs).

Two rules:

- **One `DbContext` per report.** A projection brings all the tables of its context into the store, so a shared context
  would bring the tables of other reports as well.
- **`ValueGeneratedNever()` on every id we set ourselves, also in child rows.** Without it EF Core takes a new child row
  for a stored one, the update finds nothing, and the whole projection stops.

## The database migrator

[`SoftHouse.DbMigrator`](../src/platform/SoftHouse.DbMigrator) is a console program. It brings a database to the version
of the code and exits. There are no migration files and no history table: it compares what the code describes with what
the database has, and applies the difference.

```mermaid
flowchart TB
    code["Store configuration in C#"] --> compare{"Compare"}
    database[("Database")] --> compare
    compare -->|"the same"| done["Exit code 0"]
    compare -->|"different"| sql["Run the SQL"]
    sql --> again{"Compare again"}
    again -->|"the same"| done
    again -->|"still different"| failed["Exit code 1"]
    sql -->|"error"| failed
```

- **The description** is the one the services run on: `SalesStore.cs`, `OperationsStore.cs` and `HostStore.cs` are used
  by both, so they cannot disagree.
- **The comparison** is done by Weasel, the library under Marten and Wolverine.
- **Two steps per database**: first the Marten store (documents, events, report tables), then Wolverine's message tables.

```bash
# What would change; nothing is applied
dotnet run --project src/platform/SoftHouse.DbMigrator -- --target all --dry-run
# Apply it
dotnet run --project src/platform/SoftHouse.DbMigrator -- --target all
```

`--target` is `sales`, `operations` or `all`. Run like this, it uses the databases of `infrastructure/start.sh` (port
5442). For others set `ConnectionStrings__Sales` and `ConnectionStrings__Operations`.

It has one more command, `first-organization`, for a new installation: [the first
organization](login.md#the-first-organization). It only adds data, and refuses a database that is behind.

### Who changes the schema

| How it runs | Who applies changes |
|---|---|
| `aspire run`, production | the migrator, and the services wait until it ends |
| a service alone with `dotnet run`, tests | the service itself, when it starts |

The switch is `Database:ApplyChangesOnStartup`. A service that may not change a database and finds it behind refuses to
start: *run the DbMigrator first*.

### What it does with a difference

Tried on an empty PostgreSQL 18 with this version of the code:

| Difference | Result |
|---|---|
| new table or index | created |
| new column that may be null, in a report table | added |
| new **required** column in an existing report table | **fails**, even when the table is empty |
| changed type of a column | tries `ALTER TABLE`, fails when PostgreSQL cannot convert it by itself |
| column or index in a document table that the code does not know | **dropped** |
| column or index in a report table that the code does not know | left alone |
| table that the code does not know | left alone |

So:

- **Read the `--dry-run` before a release.** It shows drops too. It does not show whether PostgreSQL will accept the
  SQL: a type that cannot be converted fails only in the real run.
- **Do not add indexes to document tables by hand.** The next migration removes them. Put them in the configuration.
- **It does not move or recalculate data, and there is no way back** to the previous version.
- **A new property of a document or an event usually changes no table**, because it lives in the JSON. Old events do not
  have it, so the code has to expect null.

## Recipes

### Add a report

1. Add the row class and a `DbContext` of its own to the `*.ReadModel` project of the service.
2. Write the projection in the module that owns the events.
3. Register it in the module's configuration with `options.Add(..., ProjectionLifecycle.Async)`, and the `DbContext` in
   the module's services.
4. Read it behind a port in `Application/Port`, with an endpoint in the host.
5. Test it with events that come in several batches. A row that comes back from the table behaves differently from a new
   one, and that is where projections break.

A new projection starts from the first event, so it also fills itself with the past.

### Change a report

New code changes only what happens from now on. Rows already in the table stay as they were. To calculate them again, or
to add a required column, make the table anew. It loses nothing, because the events stay:

1. Stop the service.
2. Drop the table and forget how far its projection got, in the database of that service:

   ```sql
   drop table reports.sales_funnel;
   delete from events.mt_event_progression where name = 'SalesFunnelRow:All';
   ```

3. Run the migrator, which creates the table.
4. Start the service. The projection reads all events again and fills the table. Until it ends, the report is
   incomplete.

The name is the row class with `:All`. A report with child tables needs all of them dropped. Do this only to tables in
`reports`, and never to anything else in `events`.

### A list or a report shows old data

1. Ask the service for `/health/projections`. It names a projection that stopped.
2. Look in the log of that service for `Failure in shard`. The exception below it is the reason.
3. Fix the code and start the service. The projection continues from where it stopped.
