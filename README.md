<div align="center">

# SoftHouse

**The backend of a fictional software house: from the first talk with a client to the last approved hour.**

A salesperson wins a deal, the deal becomes a project, the team books hours on it, and when the sold hours run out the
salesperson is told to call the client. Two event-sourced services, one message broker between them.

![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL 18](https://img.shields.io/badge/PostgreSQL-18-4169E1?logo=postgresql&logoColor=white)
![RabbitMQ 4](https://img.shields.io/badge/RabbitMQ-4-FF6600?logo=rabbitmq&logoColor=white)
![Marten 10](https://img.shields.io/badge/Marten-10-2E7D32)
![Wolverine 7](https://img.shields.io/badge/Wolverine-7-455A64)
![Aspire 17](https://img.shields.io/badge/Aspire-17-512BD4)
![License: MIT](https://img.shields.io/badge/License-MIT-green)

<br />

<img src="docs/screens/06-project.png" width="90%" alt="The page of a project: its status, team, budget by kind of work and milestones" />

<sub>A running project with its team, budget and milestones - real screens with the demo data, all of them in <a href="docs/screens/"><code>docs/screens/</code></a>.</sub>

</div>

---

## Why it is interesting

- **Two modular monoliths, not ten microservices.** `Sales.Api` and `Operations.Api` each have their own database and
  never call each other over HTTP. Between them there are only events on RabbitMQ, so either one can be down while the
  other works: a test wins a deal before Operations has ever started, and the project still appears.
- **A message is never sent without its change, or the other way round.** The event and the outgoing message are saved
  in one transaction (Wolverine's outbox) and sent after the commit.
- **A failure delays a message, it does not lose it.** Tests stop the broker, stop the other host and abandon a message
  in the outbox, and the project still appears. A short database failure is tried again; a message that keeps failing is
  put aside in the host's own database, from where it can be replayed.
- **A message delivered twice does nothing the second time.** A project has the id of the sale it comes from, a month
  of work is booked once per project, and the id of a planned call is computed from the project and the threshold.
- **Handlers are plain static functions.** They take the command and the current state and return an event. Most rules
  are tested without a database, a broker or a host.
- **The same events feed different reads.** Details are rebuilt from the stream on each read, so you see your own
  change at once. Lists are documents kept by a background projection. The reports (budgets, the sales funnel,
  people's hours) are plain SQL tables, filled through EF Core, that any reporting tool can query. When such a
  projection stops, `/health/projections` of its host says which one, and Aspire shows the host as unhealthy.
- **No token reaches the browser.** It holds only the id of a session. The access token lives 10 minutes, a refresh token
  works once, and "Sign out everywhere" ends all browsers of a person.
- **Another organization's data does not exist.** Asking for it gives 404, not 403, which would confirm the id.
- **One description runs development and makes production.** `aspire run` starts everything locally, and
  `aspire publish` turns the same code into a Docker Compose file with health checks and a starting order.
- **Personal data is not an event.** The name, address and number of a contact person are a plain document, so they can
  be corrected and deleted for good. The history of an opportunity holds only an id.
- **Lists made for many clients.** Nothing loads all of them: a client is picked from the 25 newest or found by typing a
  part of the name or the tax ID. Trigram indexes of PostgreSQL keep a search at a few milliseconds, measured with
  20,000 clients and 40,000 opportunities.
- **534 tests**, 227 of them against real PostgreSQL, RabbitMQ, Keycloak and Redis containers or a running host.

## Screenshots

Taken from the running system with the demo data below; nothing on them is a mock-up.

| | |
|---|---|
| <img src="docs/screens/02-opportunities.png" alt="The list of opportunities" /> | <img src="docs/screens/03-opportunity.png" alt="An opportunity in negotiation" /> |
| **Opportunities**: what may be sold, searched by title or client and filtered by stage. | **An opportunity**: its stage, every version of the offer, follow-ups and whom to talk to. |
| <img src="docs/screens/13-clients.png" alt="The list of clients filtered by industry" /> | <img src="docs/screens/14-new-opportunity.png" alt="Picking the client of a new opportunity by typing" /> |
| **Clients**: searched by name or tax ID, filtered by industry. An opportunity can be opened right from the row. | **A new opportunity**: the client is found by typing, however many there are. |
| <img src="docs/screens/04-client.png" alt="A client with its contact people" /> | <img src="docs/screens/05-projects.png" alt="The list of projects" /> |
| **A client**: the people there can be corrected and deleted for good. | **Projects**: each won opportunity becomes one. |
| <img src="docs/screens/07-month.png" alt="The month of a developer" /> | <img src="docs/screens/08-approval.png" alt="Hours waiting for approval" /> |
| **My month**: projects down, days across. Closed squares are days that cannot be booked. | **Approval**: the manager approves the hours or sends them back with a reason. |
| <img src="docs/screens/09-budgets.png" alt="The budget report" /> | <img src="docs/screens/01-today.png" alt="The start page of a sales manager" /> |
| **Budgets**: sold and approved hours, and what they are worth. | **Today**: open deals by stage and how much of each budget is used. |
| <img src="docs/screens/15-funnel.png" alt="The sales funnel" /> | <img src="docs/screens/16-hours.png" alt="Hours of every person in a month" /> |
| **The funnel**: how far opportunities get and where they are lost. For sales managers. | **Hours**: what everybody booked in a month, how much of it is approved, and who booked nothing. For project managers. |
| <img src="docs/screens/22-people.png" alt="The people of an organization and their accounts" /> | <img src="docs/screens/23-add-person.png" alt="Adding a person with their roles" /> |
| An administrator sees who works here, and blocks those who leave | A new person gets an account in Keycloak by itself |

Signing in, on Keycloak's page in the look of the web:

<img src="docs/screens/21-sign-in.png" alt="The sign-in page" />

The same pages on a phone:

| | | |
|---|---|---|
| <img src="docs/screens/10-phone-today.png" width="260" alt="The start page on a phone" /> | <img src="docs/screens/11-phone-project.png" width="260" alt="A project on hold on a phone" /> | <img src="docs/screens/12-phone-month.png" width="260" alt="The month of hours on a phone" /> |
| **Today** | **A project on hold**, with the reason | **My month**: the project stays in sight while the days scroll |

What `aspire run` shows in its dashboard:

| | |
|---|---|
| <img src="docs/screens/17-aspire-resources.png" alt="The resources of the system in the Aspire dashboard" /> | <img src="docs/screens/18-aspire-graph.png" alt="The graph of the resources" /> |
| **Resources**: databases, broker, Keycloak, Redis, migrators and hosts, started in order by one command. | **The graph**: what depends on what. The web knows only the gateway, Keycloak and Redis. |
| <img src="docs/screens/19-aspire-trace.png" alt="The trace of a won opportunity" /> | <img src="docs/screens/20-aspire-unhealthy.png" alt="A host reported as unhealthy" /> |
| **One trace**: an opportunity is won in Sales, and the event reaches Operations through RabbitMQ. | **A stopped projection**, caused on purpose: `sales-api` is unhealthy but keeps answering. |

## Architecture

```mermaid
flowchart TB
    client["👤 Sales, managers, developers"]
    subgraph w["Web · Blazor"]
        web["pages"]
    end
    subgraph gw["Gateway · YARP"]
        proxy["routes, API docs"]
    end
    subgraph s["Sales.Api"]
        sales["<b>Sales</b><br/>clients, opportunities, offers, follow-ups"]
    end
    subgraph o["Operations.Api"]
        people["<b>People</b><br/>organizations, who works there"]
        delivery["<b>Delivery</b><br/>projects, teams, budgets"]
        timesheets["<b>Timesheets</b><br/>hours, months, approvals"]
        reports["<b>Reports</b><br/>plain SQL tables"]
    end
    mq{{"RabbitMQ"}}
    kc["Keycloak<br/>signing in"]
    redis[("Redis<br/>sessions")]
    sdb[("softhouse_sales")]
    odb[("softhouse_operations")]

    client --> web
    client --> kc
    web --> kc
    web --> redis
    web -->|"HTTP + JWT"| proxy
    proxy --> sales
    proxy --> people
    proxy --> delivery
    proxy --> timesheets
    sales <-->|"events"| mq
    mq <-->|"events"| delivery
    timesheets -->|"TimesheetApproved<br/>durable local queue"| delivery
    delivery -->|"projection"| reports
    timesheets -->|"projection"| reports
    sales --> sdb
    people --> odb
    delivery --> odb
    timesheets --> odb

    classDef proc fill:#eef4ff,stroke:#1e4f91,color:#0b1f3a
    class web,proxy,sales,people,delivery,timesheets,reports proc
```

Every host checks the token itself, with the public key of Keycloak, instead of trusting the gateway. Modules inside one host do not reference each other
either: they know only each other's `*.Contracts` projects and small ports in `SharedKernel`.

### One request

Winning an opportunity, and how it becomes a project in the other service:

```mermaid
sequenceDiagram
    autonumber
    actor S as Salesperson
    participant G as Gateway
    participant A as Sales.Api
    participant D as Sales database
    participant Q as RabbitMQ
    participant O as Operations.Api
    S->>G: POST /api/sales/opportunities/{id}/win
    G->>A: forward with the token
    A->>D: read the opportunity's events
    alt no accepted offer or already closed
        A-->>S: 400 with the reason
    else won
        A->>D: one transaction · event and outgoing message
        A-->>S: 200
        A->>Q: OpportunityWon
        Q->>O: OpportunityWon
        O->>O: plan the project unless it exists
    end
```

## Flows

### From a sale back to the salesperson

```mermaid
flowchart TB
    won["Opportunity won"]
    won --> m1(["OpportunityWon"])
    m1 --> planned["Project planned<br/>with the sold hours"]
    planned --> started["Project started<br/>team added"]
    started --> hours["Hours booked<br/>month submitted"]
    hours --> approved["Hours approved<br/>by each project's manager"]
    approved --> m2(["TimesheetApproved"])
    m2 ==> budget["Budget used"]
    budget -->|"80% or 100%"| m3(["ProjectBudgetThresholdReached"])
    m3 --> call["Phone call planned<br/>for the salesperson"]

    classDef msg fill:#fff4e0,stroke:#b26a00,color:#3a2400
    classDef heart fill:#e6f4ea,stroke:#2e7d32,color:#10331a
    class m1,m2,m3 msg
    class budget heart
```

The orange ones are messages. `TimesheetApproved` stays inside Operations; the other two cross between the services.

### Life of an opportunity

```mermaid
stateDiagram-v2
    direction LR
    state "Lead · Qualified · Proposal · Negotiation" as InProgress
    [*] --> InProgress : open
    InProgress --> Won : win
    InProgress --> Lost : lose
    Won --> [*]
    Lost --> [*]
```

While it is open it can move between any two of the four stages, also back. Winning needs an accepted offer, losing
needs a reason, and both are final.

### Life of a project

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Planned : the sale was won
    Planned --> Active : start
    Planned --> Cancelled : cancel - with a reason
    Active --> OnHold : hold - with a reason
    OnHold --> Active : resume
    Active --> Closed : close
    OnHold --> Closed : close
    Closed --> [*]
    Cancelled --> [*]
```

### Life of a month of work

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Open : first hours booked
    Open --> Submitted : submit
    Submitted --> Approved : every project's manager approved
    Submitted --> Rejected : a manager rejected - with a reason
    Rejected --> Submitted : correct and submit again
    Approved --> Correcting : correct - with a reason
    Correcting --> Submitted : submit again
    Approved --> [*]
```

A correction leaves the approved hours in the budgets until every manager approves the month again; then only the
difference is booked, also a negative one. A manager whose project has lost all its hours approves that too.

## Run it

You need Docker, the [.NET 11 SDK](https://dotnet.microsoft.com/download) and the Aspire CLI
(`dotnet tool install --global Aspire.Cli`).

```bash
aspire run
```

That starts PostgreSQL, RabbitMQ, Redis, Keycloak, the migrations, both hosts, the gateway and the web, with logs and
traces in one dashboard.

| What | Where |
|---|---|
| Web, click a person to sign in, or use `mia` with the password `demo` ([all accounts](docs/login.md#the-demo-accounts)) | http://localhost:5114 |
| Keycloak, user and password `admin` | http://localhost:5115/admin |
| Gateway | http://localhost:5113 |
| API docs, with "Try it" | http://localhost:5113/scalar |
| Aspire dashboard | the address `aspire run` prints |
| PostgreSQL | `127.0.0.1:7443`, databases `softhouse_sales` and `softhouse_operations` |

### Demo data

Get a token for a demo user, then fill both services with one call. It works once per database.

```bash
token() {
  curl -s http://localhost:5115/realms/softhouse/protocol/openid-connect/token \
    -d grant_type=password -d client_id=softhouse-cli -d username="$1" -d password=demo | jq -r .access_token
}

curl -X POST http://localhost:5113/api/sales/demo-data -H "Authorization: Bearer $(token mia)"
curl http://localhost:5113/api/reports/project-budget -H "Authorization: Bearer $(token pat)" | jq
```

The seed plays a story of five clients and nine opportunities through the same commands the API uses: four are won and
become projects, with teams and approved hours. The report fills in a few seconds later. `mia` is a sales manager and
`pat` a project manager; the [guide to signing in](docs/login.md#the-demo-accounts) lists everybody.

### Databases and broker only

To run the hosts from an IDE, `infrastructure/start.sh` (or `start.ps1`) starts just the infrastructure and the
migrations in Docker Compose:

```bash
cd infrastructure
./start.sh --init-env   # once
./start.sh
```

### Production compose file

```bash
aspire publish -o artifacts/production
```

This writes `docker-compose.yaml` and an `.env` to fill in with passwords and image names. The images are built
separately from the five `Dockerfile.*` files. Volumes keep the databases, the broker's queues and the keys of the
web's sessions, so a new version of the web signs nobody out. Put a proxy with HTTPS in front of the gateway and the web.
The demo Keycloak stays out: a deployment names its own identity provider
([what it has to send](docs/login.md#before-production)).

## Tests

| Tests | Number | Need Docker |
|---|---|---|
| Rules of Sales, People, Delivery and Timesheets (`*.Domain.Tests`) | 208 | no |
| Each host over HTTP, the gateway, the store and the migrator (`IntegrationTests.*`) | 193 | yes |
| Signing in with the real Keycloak and Redis: accounts, renewing tokens, signing out (`IntegrationTests.Login`) | 25 | yes |
| The web: signing in, dates and times, the calendar, offers, the month of hours, suggestions and filters (`Web.Tests`) | 98 | no |
| Both hosts with a broker between them (`IntegrationTests.Flow`) | 10 | yes |

```bash
dotnet test src/sales-service/SoftHouse.Sales.Domain.Tests
dotnet test src/tests/SoftHouse.IntegrationTests.Flow
```

## Stack

| Area | Choice |
|---|---|
| Signing in | Keycloak (OpenID Connect), sessions in Redis |
| Runtime | .NET 11, ASP.NET Core minimal APIs |
| Events and documents | Marten on PostgreSQL 18 |
| Messaging | Wolverine with RabbitMQ, durable outbox and inbox |
| Report tables | EF Core, written by a Marten projection |
| Gateway | YARP |
| Web | Blazor (interactive server), HeroUI styles with own components, Tailwind CSS, API clients generated by Kiota |
| Local run and deployment | Aspire, Docker Compose |
| Observability | OpenTelemetry, Serilog |
| API docs | OpenAPI, Scalar |
| Tests | xUnit, NSubstitute, Testcontainers |

## Where things are

| Path | What is in it |
|---|---|
| [`src/sales-service/`](src/sales-service) | `Sales.Api`, the Sales module, its contracts, seed and tests |
| [`src/operations-service/`](src/operations-service) | `Operations.Api`, People, Delivery, Timesheets, the report tables and tests |
| [`src/gateway/`](src/gateway) | the gateway and its tests |
| [`src/web/`](src/web) | the web front end, the generated API clients and tests |
| [`src/shared-kernel/`](src/shared-kernel) | what every module may use |
| [`src/platform/`](src/platform) | host setup, observability, the migrator and the Aspire AppHost |
| [`src/tests/`](src/tests) | tests of several services together |
| [`docs/guide.md`](docs/guide.md) | how it works inside: events, projections, report tables and the migrator |
| [`docs/web.md`](docs/web.md) | how the web works: Blazor, the session and the API clients |
| [`docs/login.md`](docs/login.md) | signing in: the demo accounts, tokens, the session and Keycloak |
| [`docs/screens/`](docs/screens) | the screenshots |
| [`infrastructure/`](infrastructure) | the local compose stack, and Keycloak's realm and sign-in page |
| [`CLAUDE.md`](CLAUDE.md) | working rules of the repository, also for AI agents |
| [`wolverine-handlers.md`](.claude/rules/wolverine-handlers.md) | how a handler is written, and the traps of Wolverine and Marten |

## Status

A portfolio project: the flow above works from end to end. The web covers opportunities from the first lead to won or
lost, with offers and follow-ups, the clients with their contact people, projects with their team, budget and milestones,
hours and their approval. People sign in with Keycloak; its accounts are
demo ones, and a deployment brings its own provider.

## License

[MIT](LICENSE)
