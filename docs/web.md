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
    web["SoftHouse.Web<br/>components, access token"]
    gateway["Gateway"]
    sales["Sales.Api"]
    operations["Operations.Api"]

    browser <-->|"WebSocket<br/>clicks and changes of the page"| web
    web -->|"HTTP with the token"| gateway
    gateway --> sales
    gateway --> operations
```

- **The browser never calls the API.** It talks only to the web, and the web calls the gateway.
- **The web has no database and no business rules.** It knows the API only through the generated clients.
- **The web decides what to show, the API decides what is allowed.**

## Blazor Server: where the code runs

The C# of a page runs on the server. The browser gets HTML, sends clicks and typing over a WebSocket, and receives only
what has changed on the page. One open tab has one such connection, called a *circuit*, with its own state on the server.

- **The fields of a component live as long as its page is open.** A reload starts from nothing. What should survive it,
  like filters, is kept in the address.
- **Scoped services live as long as the circuit**, not as long as one request. The API clients are scoped, so each tab
  has its own.
- **Every click is a trip to the server.** Without a connection the page does not work.
- **Two kinds of pages.** The sign-in page is plain HTML with a form. All the others are interactive. This is decided in
  one place, [`App.razor`](../src/web/SoftHouse.Web/Components/App.razor).
- **No prerendering.** Interactive pages are not rendered first as plain HTML. Otherwise every page would ask the API
  twice.

## Signing in and the session

There are two secrets with different jobs:

| | Access token (JWT) | Session cookie `softhouse.session` |
|---|---|---|
| Who makes it | the gateway | the web |
| What it is for | proves to the API who is calling | proves to the web who has the page open |
| Where it is | inside the cookie, encrypted | in the browser |
| Who can read it | the web, the gateway and the services | only the web |
| Valid for | 8 hours | as long as the token in it |

```mermaid
sequenceDiagram
    autonumber
    actor P as Person
    participant W as Web
    participant G as Gateway
    participant A as API
    P->>W: opens /clients
    W-->>P: redirect to /sign-in
    P->>W: POST /auth/sign-in with the chosen person
    W->>G: POST /api/auth/token
    G-->>W: access token, name, roles
    W-->>P: encrypted cookie and redirect to /clients
    P->>W: opens /clients, then a WebSocket
    W->>G: GET /api/sales/clients with the token
    G->>A: the same request
    A->>A: checks the token itself
    A-->>W: the rows
    W-->>P: the changed part of the page
```

**Signing in** is in [`SignInEndpoints`](../src/web/SoftHouse.Web/Features/SignIn/SignInEndpoints.cs). It is an ordinary
form post, because an interactive page works over a WebSocket and has no HTTP response to put a cookie in. The cookie
holds the id, the name, the roles and the token of the person.

**During the session** [`SessionToken`](../src/web/SoftHouse.Web/Api/SessionToken.cs) takes the token out of the
session for every call. Nothing is stored in a database or in the memory shared by people.

**The end of the session.** The cookie ends together with the token and is not extended by using the page: there is
nothing to renew the token with. A page that is still open then gets a 401 from the API, goes to the sign-in page, and
comes back to the same address after signing in.

**Signing out** removes the cookie. It does not cancel the token, which stays valid until its time is up. It never left
the server side, though.

What protects it:

- The cookie is encrypted and closed to scripts (`HttpOnly`), and is not sent with forms of other sites
  (`SameSite=Lax`).
- Both forms carry an antiforgery token. A form without it is refused.
- After signing in only a path of this application is accepted as the address to go to, so a prepared link cannot lead to
  another site.
- Every page needs a signed-in person, unless it says otherwise (`AllowAnonymous`).

Worth knowing in production:

- **The keys that encrypt the cookie must survive a new version.** The compose file keeps them in the volume `web-keys`.
  Without it every deployment signs everybody out.
- **The cookie is not marked `Secure` behind a proxy that ends HTTPS.** The web sees plain HTTP from the proxy and is not
  set up to read the proxy's headers. Until it is, the proxy has to redirect all HTTP to HTTPS and send HSTS.
- **Several instances of the web** would need the same keys and a proxy that sends one person always to the same
  instance, because a circuit lives in one process.
- **The sign-in is a demo one**: a list of made-up people without passwords. It is on only in development
  (`DemoUsers:TokenEndpointEnabled`). In production the web has no other way to sign in yet.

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

There are three, in [`SoftHouse.ApiClient`](../src/web/SoftHouse.ApiClient): `SalesClient`, `OperationsClient`, and
`GatewayClient`, which is only for signing in. The path of an address becomes a chain of properties:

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
| the API refuses (400, 403, 404, ...) | the API's own explanation, in an `ErrorList` |
| 401, the session has ended | the sign-in page, and then the same page again |
| the service does not answer, or fails (500) | "The service does not answer. Try again in a moment." |
| the person leaves the page during the call | nothing, the call is cancelled |
| a bug in the page | "This page could not be shown", and the menu still works |

The rules are not repeated in the web. A form sends what was typed, and the API answers what is wrong with it.

## How a page is built

| Folder | What is in it |
|---|---|
| `Features/` | the pages and dialogs, by area: clients, opportunities, projects, timesheets, approvals |
| `Components/Ui/` | what all pages are made of: tables, dialogs, fields, chips |
| `Components/Layout/` | the frame, the menu and the person's button |
| `Api/` | the clients, the token and the errors |
| `Common/` | dates, formats, the person and addresses |

[`Clients.razor`](../src/web/SoftHouse.Web/Features/Clients/Clients.razor) is a good one to start with. It has most of
the patterns:

- **Filters live in the address** (`/clients?search=acme&industry=Finance`), so a filtered list can be bookmarked, sent
  and reloaded. `SearchField` waits 300 ms after the last letter.
- **`SliceTable` reads page by page**, with "Show more". When the filter changes, a late answer to the previous one is
  dropped.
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
- **JavaScript is small** and only for what the server cannot do: opening a native `<dialog>`, and moving through
  suggestions with the keyboard.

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
| "Demo sign-in is switched off here" | `DemoUsers:TokenEndpointEnabled` of the gateway |
| 403 although the button is there | the roles in the web (`Person`) and in the API differ |
| everybody is signed out after a deployment | the volume with the keys of the cookie |
| a new CSS class does nothing | `npm run css` was not run |
