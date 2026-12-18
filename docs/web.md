# Guide: how the web works

The web front end ([`SoftHouse.Web`](../src/web/SoftHouse.Web)) is Blazor running on the server. This guide explains
where its code runs, how signing in and the session work, how it calls the API through generated clients, and how a page
is built. For the rest of the system see the [main guide](guide.md).

- [The short version](#the-short-version)
- [Blazor Server: where the code runs](#blazor-server-where-the-code-runs)
- [Signing in and the session](#signing-in-and-the-session)
- [The API clients and Kiota](#the-api-clients-and-kiota)
- [When a call fails](#when-a-call-fails)
- [How a page is built](#how-a-page-is-built)
- [Styles, icons and JavaScript](#styles-icons-and-javascript)
- [Recipes](#recipes)

## The short version

```mermaid
flowchart LR
    browser["Browser<br/>HTML, encrypted cookie"]
    keycloak["Keycloak<br/>signing in"]
    web["SoftHouse.Web<br/>components"]
    redis[("Redis<br/>sessions, tokens")]
    gateway["Gateway"]
    sales["Sales.Api"]
    operations["Operations.Api"]

    browser <-->|"WebSocket<br/>clicks and changes of the page"| web
    browser -->|"name and password"| keycloak
    web --> redis
    web -->|"codes for tokens"| keycloak
    web -->|"HTTP with the token"| gateway
    gateway --> sales
    gateway --> operations
```

- **The browser never calls the API.** It talks only to the web, and the web calls the gateway.
- **The web has no database of its own and no business rules.** It keeps only sessions, in Redis. It knows the API only through the generated clients.
- **The web decides what to show, the API decides what is allowed.**

## Blazor Server: where the code runs

The C# of a page runs on the server. The browser gets HTML, sends clicks and typing over a WebSocket, and receives only
what has changed on the page. One open tab has one such connection, called a *circuit*, with its own state on the server.

- **The fields of a component live as long as its page is open.** A reload starts from nothing. What should survive it,
  like filters, is kept in the address.
- **Scoped services live as long as the circuit**, not as long as one request. The API clients are scoped, so each tab
  has its own.
- **Every click is a trip to the server.** Without a connection the page does not work.
- **Two kinds of pages.** The pages about errors are plain HTML. All the others are interactive. This is decided in
  one place, [`App.razor`](../src/web/SoftHouse.Web/Components/App.razor). The sign-in page is Keycloak's.
- **No prerendering.** Interactive pages are not rendered first as plain HTML. Otherwise every page would ask the API
  twice.

## Signing in and the session

Keycloak signs people in, on its own page. The web keeps the session in Redis, and the browser gets only a cookie with
its id. The [guide to signing in](login.md) has the accounts, the tokens and how a session ends. Here is what it means
for the code of the web:

- **The code is in [`Session/`](../src/web/SoftHouse.Web/Session).** `SetupLogin` connects everything, `SessionStore`
  is Redis, and `SessionTokens` gives out and renews access tokens.
- **A call takes its token from the session each time**, through `CircuitToken`. A page that has been open for hours
  still calls with a fresh one.
- **The person in a component is as they were when the page was opened.** It is enough for showing the menu; the API
  decides with the roles in the current token.
- **Going to Keycloak and back are ordinary requests** ([`SignInEndpoints`](../src/web/SoftHouse.Web/Features/SignIn/SignInEndpoints.cs)),
  because an interactive page works over a WebSocket and has no HTTP response to put a cookie or a redirect in.
- After signing in only a path of this application is accepted as the address to go to, so a prepared link cannot lead to
  another site.
- Every page needs a signed-in person, unless it says otherwise (`AllowAnonymous`).

Worth knowing in production:

- **The keys that encrypt the cookie and the sessions must survive a new version.** The compose file keeps them in the
  volume `web-keys`. Without it every deployment signs everybody out.
- **The cookies are `Secure`, so the web needs HTTPS in front of it.** It learns from the proxy that the browser used
  HTTPS, and believes only the networks in `Web:TrustedProxies`.
- **Several instances of the web** share the sessions in Redis, but they would also need the same keys and a proxy that
  sends one person always to the same instance, because a circuit lives in one process.

## The API clients and Kiota

Nobody writes HTTP calls or copies of the API's models by hand. Kiota, a generator from Microsoft, writes them from the
description that each API publishes:

```mermaid
flowchart LR
    api["Endpoints in C#"] --> document["OpenAPI document"]
    document -->|"fetched and tidied<br/>generate.sh --fetch"| saved["openapi/*.json<br/>kept in git"]
    saved -->|"Kiota"| clients["Generated/<br/>C# clients"]
    clients --> pages["Pages"]
```

There are two, in [`SoftHouse.ApiClient`](../src/web/SoftHouse.ApiClient): `SalesClient` and `OperationsClient`.
The path of an address becomes a chain of properties:

```csharp
// GET /api/sales/clients?search=acme&page=1
var slice = await Sales.Api.Sales.Clients.GetAsync(
    request =>
    {
        request.QueryParameters.Search = "acme";
        request.QueryParameters.Page = 1;
    },
    ct
);
```

- **A change of the API that breaks a page is a build error**, not a surprise in the browser.
- **The documents are in git**, so a review shows the change of the API next to the change of the client.
- **`normalize.jq` tidies the documents first**, so that money is `decimal` and numbers are plain numbers.
- **Every property of a generated model can be null.** That is how Kiota writes them, also for values the API always
  sends. Hence `slice?.Content` and `is { } id` in the pages.
- **Never edit `Generated/`.** The next run overwrites it.

[`GatewayClients`](../src/web/SoftHouse.Web/Api/GatewayClients.cs) connects them: the address of the gateway
(`Web:GatewayAddress`), a limit of 30 seconds for a call, and the token of the signed-in person.

## When a call fails

A component that calls the API derives from
[`ApiComponent`](../src/web/SoftHouse.Web/Components/Ui/ApiComponent.cs) and wraps the call in `CallAsync`:

```csharp
await CallAsync(async ct => _project = await Operations.Api.Delivery.Projects[Id].GetAsync(cancellationToken: ct));
```

| What happens | What the person sees |
|---|---|
| the API refuses a field of a form (400) | the API's message under that field, which gets the focus |
| the API refuses (403, 404, 409, ...) | the API's own explanation, in an `ErrorList` |
| the session has ended | the sign-in page, and then the same page again |
| 401, the API refuses the token | the same, and Keycloak asks for the password in any case |
| the service does not answer, or fails (500) | "The service does not answer. Try again in a moment." |
| the person leaves the page during the call | nothing, the call is cancelled |
| a bug in the page | "This page could not be shown", and the menu still works |

The rules are not repeated in the web. A form sends what was typed, and the API answers what is wrong with it. The answer
has every message in `validationErrors`, and in `fieldErrors` those that belong to a field, under its name in the request:

1. In the API a handler names the field: `errors.Take(TaxId.TryCreate(command.TaxId), nameof(command.TaxId))`.
2. In the form a [`Field`](../src/web/SoftHouse.Web/Components/Ui/Field.razor) around the control has the same name,
   `Name="@nameof(RegisterClientRequest.TaxId)"`, and shows the message.
3. [`FormErrors`](../src/web/SoftHouse.Web/Components/Ui/FormErrors.razor), first in the `EditForm`, gives the messages to
   the fields and shows the rest above them, so a message without a field is never lost.

The forms of Sales work this way. Those of Operations still show everything above the form, because its handlers do not
name the fields yet.

## How a page is built

| Folder | What is in it |
|---|---|
| `Features/` | the pages and dialogs, by area: clients, opportunities, projects, timesheets, approvals, people |
| `Components/Ui/` | what all pages are made of: tables, dialogs, fields, chips |
| `Components/Layout/` | the frame, the menu and the person's button |
| `Api/` | the clients and the errors |
| `Session/` | signing in, the sessions in Redis and the tokens |
| `Common/` | dates, formats, the person and addresses |

[`Clients.razor`](../src/web/SoftHouse.Web/Features/Clients/Clients.razor) is a good one to start with. It has most of
the patterns:

- **Filters live in the address** (`/clients?search=acme&industry=Finance`), so a filtered list can be bookmarked, sent
  and reloaded. `SearchField` waits 300 ms after the last letter.
- **`SliceTable` reads page by page**, with "Show more". When the filter changes, a late answer to the previous one is
  dropped.
- **The order of a list lives in the address too.** A `SortHeader` in place of a `<th>` changes it, and the API does the
  ordering, because the page has only some of the rows.
- **`SuggestField` picks one of many** by typing. It shows the 25 newest first and searches on the server.
- **A dialog is shown by a field of the page** (`@if (_registering)`). It calls the API itself and tells the page what
  came out of it. A click beside it closes it only when there is no form inside, so nothing typed is lost.
- **Roles decide what is shown**, through [`Person`](../src/web/SoftHouse.Web/Common/Person.cs), e.g.
  `person.SellsDeals`. It is a convenience, not protection: the API checks the role again.
- **Times go through `AppClock`.** The API speaks UTC, people see the zone from `Web:TimeZone`.

## Styles, icons and JavaScript

- **Styles** are Tailwind CSS with the styles of HeroUI. The components themselves are ours, in Razor.
- **The results are in git** (`wwwroot/app.css`, icons, fonts), so running and building need no Node. After using a new
  CSS class run `npm run css` in `src/web/SoftHouse.Web`, after adding an icon `npm run assets`.
- **JavaScript is small** and only for what the server cannot do: opening a native `<dialog>`, moving through
  suggestions with the keyboard, and scrolling a month to today.
- **Two ambers and two lines.** `signal` is decoration on paper and the focus on navy; `signal-strong` is the focus and
  marks with a meaning on paper. `border` divides what is inside a card; `border-strong` is the edge of cards, tables and
  fields, with a contrast of 3:1.

## Recipes

### Use a new or changed endpoint

1. Change the API and start the system with `aspire run`.
2. Refresh the clients:

   ```bash
   src/web/SoftHouse.ApiClient/generate.sh --fetch
   ```

3. Build. Errors show the pages that the change touches.
4. Commit the documents and the generated clients together with the change.

Do it before writing the page: `aspire run` builds the web too, and a page that uses a client that does not exist yet
would stop it.

### Add a page

1. Add a `.razor` file in `Features/<area>/` with `@page "/address"` and inject the client it needs.
2. Wrap calls in `CallAsync`, or use `SliceTable` for a list.
3. Add it to [`Menu.cs`](../src/web/SoftHouse.Web/Components/Layout/Menu.cs), with the roles that see it.

### Something does not work

| What you see | Where to look |
|---|---|
| "The service does not answer" | is the gateway running, and is `Web:GatewayAddress` right |
| signing in does not work | the table in the [guide to signing in](login.md#something-does-not-work) |
| 403 although the button is there | the roles in the web (`Person`) and in the API differ |
| everybody is signed out after a deployment | the volume with the keys of the cookie |
| a new CSS class does nothing | `npm run css` was not run |
| VS Code says a class "can be written as" another | run `npm run classes:fix`, then `npm run css` |
