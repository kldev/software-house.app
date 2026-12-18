# softhouse

Backend of a fictional software house: two modular monoliths (`Sales.Api`, `Operations.Api`) behind a YARP gateway
and a Blazor front end, on .NET 11, Marten, Wolverine, PostgreSQL and RabbitMQ.

## How we work

1. One request is one step: the change, its tests, one commit on `main`. Then a short report and a question about the
   next step.
2. Code, comments, commit messages and documents are in English. Commits follow Conventional Commits.
3. The repository is public: no client names, personal data, secrets or private infrastructure, not even as examples.
4. Never push, open a pull request or create a remote without the owner's explicit consent, given for that push.

### Before every commit, in this order

1. `dotnet csharpier format .`
2. `dotnet build SoftHouse.slnx` - no warnings.
3. `scripts/inspect-code.sh --no-build` - the JetBrains inspection (`jb`). **No commit without it.** Fix everything
   under "To fix" and look through "Not used yet" for code that really is dead. If `jb` is missing or fails, say so;
   never report the inspection as done.
4. Tests of the projects the change touches (`dotnet test <project> --filter ...`), not the whole solution. After a
   fix from step 3, run them again.
5. Commit. Fixes from the inspection belong in the same commit as the change.

A false alarm is silenced where it occurs, with the reason: `// ReSharper disable once <Rule> - <why>`, or a section at
the end of `.editorconfig` when it concerns a whole kind of file.

**The inspection is not always right about Wolverine and Marten**: following it there can break the host or lose data.
Read `.claude/rules/wolverine-handlers.md` before writing a handler, an aggregate or a projection.

### Also check, when it applies

- New or changed handler, or a dependency of one: `codegen preview` of its host, as that file describes.
- New project or `ProjectReference`: a `COPY` line in every Dockerfile whose project depends on it, and
  `docker build -f Dockerfile.<name> .` for each of them.
- Change in a host's `Program.cs`, the gateway or the AppHost: start it for real with `aspire run` and call it through
  the gateway. Stop what you started.

## Where things are

Two levels only: a folder in `src/`, and the projects right in it. A service has its tests next to its code.

| Folder in `src/` | What is in it |
|---|---|
| `sales-service/` | `Sales.Api`, the Sales module, its contracts, seed and tests |
| `operations-service/` | `Operations.Api`, the People, Delivery and Timesheets modules, their contracts, seed and tests |
| `gateway/` | the YARP gateway and its tests |
| `web/` | `SoftHouse.Web` (Blazor), `SoftHouse.ApiClient` (written by Kiota) and the tests |
| `shared-kernel/` | `SharedKernel`: what every module may use |
| `platform/` | what hosts are built on or started with: `Hosting`, `Observability`, `DbMigrator`, `AppHost`, `Seed` |
| `tests/` | only tests of several services together, and what all integration tests share |

A new service is a new `<name>-service/` folder in `src/`.

## Run

- `aspire run` - everything in one dashboard; or `infrastructure/start.sh` - databases and broker in docker compose,
  hosts with `dotnet run`.
- `aspire publish -o artifacts/production` - the production `docker-compose.yaml` and its `.env`, made from the AppHost
  and `ProductionCompose.cs`; never edit the result by hand. It builds no images: build the five `Dockerfile.*` and put
  their names in `.env`, with the passwords. Publishing again keeps what `.env` already has.
- Demo data for both hosts: `POST /api/sales/demo-data` through the gateway, as `mia` (a sales manager). Once per
  database, and only where `Seed:Enabled` is true (Development).
- The demo accounts are in `demo-users.json` (`SoftHouse.Seed`) and in `infrastructure/keycloak/softhouse-realm.json`, with the
  same ids; change both. Their password comes from `infrastructure/.env` (`docs/login.md`).
- `*.Domain.Tests` need no Docker; `IntegrationTests.*` start their own containers.
- A host test signs in with `fixture.Host.CreateClientFor(TestUser.With(Roles.Sales))` and waits for anything
  asynchronous with `Eventually.AssertAsync`, never with a fixed delay.

## Web

- Pages use the generated clients and their models; no models of our own for the same data. After a change of an API:
  `src/web/SoftHouse.ApiClient/generate.sh --fetch` with the gateway running. Do it before writing the pages that
  need the change, because `aspire run` builds the web too. Never edit `Generated/`.
- Tokens stay in `Session/`: a page never reads one, and no token goes into a claim, a log or the HTML.
- A component that calls the API derives from `ApiComponent` and wraps every call in `CallAsync`: it shows refusals and
  handles an ended session. Roles only decide what is shown; the API decides what is allowed.
- Every table is a `Table`, or a `SliceTable` when it reads page by page; no `<table>` of a page's own. The class `num`
  is for numbers, `money` for the amounts of a list, `day` for dates, and `row-open` for the link or button that opens
  the row from anywhere in it.
- One of many (a client) is picked with `SuggestField`, which searches on the server; never a select filled with one page.
- Filters of a list live in the address: `SearchField`, `FilterTabs`, `FilterSelect`. A link that changes one is made with
  `Navigation.With(...)`, which keeps the others.
- A list is ordered by its API, through `SortHeader` and `SortOrder`; never by sorting the rows that were read.
- A form has `FormErrors` first in its `EditForm` and a `Field` around every control the API checks, with the name from the
  request (`docs/web.md`). In the API `Errors.Take` and `Errors.Require` get the same name.
- The buttons that end a dialog stand in `dialog-actions`; one that ends or deletes something is red (`Destroys`).
- Times go through `AppClock`, both ways. Days and times are picked with `DateField` and `DateTimeField`.
- Tailwind classes are written in their canonical form: `npm run classes` lists the others (what VS Code marks "can be
  written as"), `npm run classes:fix` rewrites them. Then `npm run css`.
- After using a new CSS class: `npm run css` in `src/web/SoftHouse.Web`; after a new icon (`scripts/assets.mjs`):
  `npm run assets`. The results in `wwwroot/` are committed, so running and building need no Node.

## Reading the code

`.mcp.json` starts `CWM.RoslynNavigator` over `SoftHouse.slnx`. Prefer its tools (`find_symbol`, `find_references`,
`find_callers`, `get_symbol_source`, `analyze_change_impact`) to reading whole C# files. It only reads; edits go through
the files. It does not see calls from Wolverine's generated code, so "unused" there means as little as in the inspection.

## Rules of the structure

- A module references only `SharedKernel` and `*.Contracts`; never another module, a host or `Hosting`.
- The gateway references only `SoftHouse.Observability`; the web only that and `SoftHouse.ApiClient`. The web calls
  nothing but the gateway, Keycloak and Redis.
- The hosts never call each other over HTTP: between them there are only events on RabbitMQ.
- `SoftHouse.Sales.Seed` and `SoftHouse.Operations.Seed` each know only their host's modules and invoke only their
  commands, never write to the store. The story passes from one to the other as a message (`SoftHouse.Seed`).
- `SoftHouse.Reports.ReadModel` (Operations) and `SoftHouse.Sales.Reports.ReadModel` hold plain SQL tables for reports
  (schema `reports` of their host's database), one `DbContext` per report. A projection in the module that owns the
  events fills them and Marten creates them: no EF Core migrations.
- Organizations and people are the People module's (Operations). Other modules see them through `IUserSnapshotRepository`.
  An account in Keycloak follows the person, never the other way: a change goes through a command of the module, which
  sends `SynchronizeAccount`.
  With `Seed:Enabled` the host adds the missing ones of `demo-users.json` when it starts; without it nobody is there.
- Only `SoftHouse.DbMigrator` changes the schema outside a developer's machine. Its command `first-organization` opens a
  new installation (`docs/login.md`): no bus there, so it calls `FirstOrganization` of the People module directly.
