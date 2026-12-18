# Guide: signing in

How people sign in, which demo accounts there are, and what happens to the tokens. Keycloak signs people in, the web
keeps their session in Redis, and each API checks every token by itself. The rest of the web is in [its guide](web.md).

- [The demo accounts](#the-demo-accounts)
- [The addresses](#the-addresses)
- [How signing in works](#how-signing-in-works)
- [The way back from Keycloak](#the-way-back-from-keycloak)
- [Three tokens and a cookie](#three-tokens-and-a-cookie)
- [Renewing the access token](#renewing-the-access-token)
- [How an API checks a token](#how-an-api-checks-a-token)
- [The end of a session](#the-end-of-a-session)
- [The connection to Redis](#the-connection-to-redis)
- [Where the code is](#where-the-code-is)
- [The look of the sign-in page](#the-look-of-the-sign-in-page)
- [Recipes](#recipes)
- [Before production](#before-production)

## The demo accounts

Everybody is made up, and everybody has the same password: **`demo`**. The sign-in page lists them all, and a click on a
person signs you in.

| Name | Person | Organization | Roles | Good for seeing |
|---|---|---|---|---|
| `mia` | Mia Manager | Demo Software House | Sales, SalesManager | all opportunities, the funnel, budgets |
| `sam` | Sam Seller | Demo Software House | Sales | changing only their own opportunities |
| `sky` | Sky Seller | Demo Software House | Sales | the same as a second salesperson |
| `pat` | Pat Planner | Demo Software House | ProjectManager | projects, approvals, the report of hours |
| `dev` | Dev Builder | Demo Software House | Developer | booking hours |
| `tess` | Tess Tester | Demo Software House | Developer | booking hours |
| `oli` | Oli Outsider | Other Software House | Sales, SalesManager, ProjectManager | that another organization sees nothing of the first |
| `ada` | Ada Admin | Demo Software House | OrganizationAdmin | [adding people](#add-a-person) and giving roles |

The password is `DemoUserPassword` in `infrastructure/.env`, copied from
[`.env-sample`](../infrastructure/.env-sample) with `infrastructure/start.sh --init-env`. Both ways of running read it
from there. `aspire run` works without the file too and then uses `demo`, from
[`appsettings.Development.json`](../src/platform/SoftHouse.AppHost/appsettings.Development.json).

**A simple password in a public repository is fine only because this is a demo.** None of these accounts gets into the
production compose file, and the page lists them only where Keycloak has the variable `DEMO_USER_PASSWORD`.

## The addresses

| | `aspire run` | `infrastructure/start.sh` |
|---|---|---|
| Web | http://localhost:5114 | http://localhost:5114, started by hand |
| Keycloak's console, user `admin`, password `KeycloakAdminPassword` (`admin`) | http://localhost:5115/admin | http://localhost:5125/admin |
| Redis | in the Aspire dashboard | `localhost:6389` |

The accounts are in the realm `softhouse`, so choose it in the console first. Neither Keycloak nor Redis has a volume:
a new container imports [the realm file](../infrastructure/keycloak/softhouse-realm.json) again, and what was changed in
the console is gone.

## How signing in works

```mermaid
sequenceDiagram
    autonumber
    actor P as Browser
    participant W as Web
    participant K as Keycloak
    participant R as Redis
    participant A as API
    P->>W: opens /clients
    W-->>P: redirect to Keycloak
    P->>K: name and password
    K-->>P: redirect back with a one-time code
    P->>W: /signin-oidc with the code
    W->>K: the code and the secret of the web
    K-->>W: access, refresh and ID token
    W->>R: the session with the tokens, encrypted
    W-->>P: cookie with the id of the session
    P->>W: opens /clients, then a WebSocket
    W->>R: the access token of this session
    W->>A: the call with the token, through the gateway
    A->>A: checks the token with the public key of Keycloak
```

This is OpenID Connect with a code and PKCE. The web never sees the password, and the browser never sees a token.

An API needs three things in a token besides the signature: the person (`sub`), the organization (`org`) and the roles
(`role`). Keycloak adds the last two with mappers in the realm file. The ids of the people are the same as in
[`demo-users.json`](../src/platform/SoftHouse.Seed/demo-users.json). A test signs in as everybody and compares the two
files.

### Where organizations and people are

| | Where | Used for |
|---|---|---|
| name, password, whether the account is blocked | Keycloak | signing in |
| organization and roles of the account | Keycloak, sent in the token | what the caller may do, and whose data they see |
| organizations and the people who work there | schema `people` of Operations' database, the [People module](../src/operations-service/SoftHouse.People) | lists, reports, choosing a manager or a team |

There is one realm for all organizations: a token says which one a person belongs to, and the APIs show only its data. A
person has one id, and it is the `sub` of their tokens. Keycloak gives every account an id of its own, so ours is in its
attribute `person_id`, which the realm sends as `sub`. The demo accounts come from the realm file with our id already.

With `Seed:Enabled`, as in development, Operations adds the people of `demo-users.json` to its database when it starts,
but only the missing ones. Sales needs no list of people; only its demo data reads the file.

**The database decides, and Keycloak follows.** An administrator (`OrganizationAdmin`) changes people only through
Operations, and only those of their own organization:

```mermaid
sequenceDiagram
    autonumber
    actor A as Administrator
    participant O as Operations
    participant D as PostgreSQL
    participant K as Keycloak
    A->>O: POST /api/delivery/people
    O->>D: the person and a message, in one transaction
    O-->>A: 201 with the id, the account is Pending
    O->>K: opens the account, sets organization and roles
    O->>D: the account is Ready
    A->>O: POST .../temporary-password
    O->>K: sets it and ends the sessions of the person
    O-->>A: the password, this one time
```

- When Keycloak does not answer, the message is tried again until it does. The person is already in the database.
- `Refused` means that Keycloak will not take the values, as when another account has the e-mail. Changing the person
  tries again.
- `External` means that this system has not touched the account, as with the demo people. Changing such a person updates
  their account too.
- The temporary password is not stored or logged. Keycloak asks for an own one at the first sign-in.
- **Blocking** somebody who leaves closes the account and ends its sessions. The person stays, because hours, projects
  and opportunities name them, but nobody can choose them for anything new. Unblocking gives back the same password and
  roles. Nobody blocks or unblocks themselves, so the last administrator cannot lock everybody out.
- A change made in Keycloak's console is not brought back here, and the next change of the person overwrites it.

Operations does this as the client `softhouse-accounts`, whose only right in Keycloak is `manage-users`. The code is
[`KeycloakAccounts`](../src/operations-service/SoftHouse.People/Infrastructure/Keycloak/KeycloakAccounts.cs).

## The way back from Keycloak

Step 5 above, `/signin-oidc`, is neither a page nor an endpoint of ours. ASP.NET Core answers it, because
[`SetupLogin`](../src/web/SoftHouse.Web/Session/SetupLogin.cs) calls `AddOpenIdConnect()` and gives it the path, which
is the constant `CallbackPath` in [`SignInEndpoints`](../src/web/SoftHouse.Web/Features/SignIn/SignInEndpoints.cs).

1. `UseAuthentication()` in [`Program.cs`](../src/web/SoftHouse.Web/Program.cs) takes the request before any page does.
2. It checks `state`: the answer must belong to a sign-in that this browser started.
3. It exchanges the code for the tokens, straight with Keycloak, and checks the ID token.
4. `SaveTokens` puts the tokens into the session, and `StoreAsync` of
   [`SessionStore`](../src/web/SoftHouse.Web/Session/SessionStore.cs) writes it to Redis.
5. The browser gets the cookie and goes back to the page it started from.

When any of this fails, `OnRemoteFailure` in `SetupLogin` writes the reason to the log and shows `/sign-in-failed`.

After signing out Keycloak sends people to `/signout-callback-oidc`, the constant `SignedOutCallbackPath`, answered in the
same way. Keycloak accepts only these two addresses, from `redirectUris` and `post.logout.redirect.uris` in the
[realm file](../infrastructure/keycloak/softhouse-realm.json), so change a path in both places.

## Three tokens and a cookie

| | What it is for | Where it is | How long |
|---|---|---|---|
| Access token | opens the API | Redis | 10 minutes |
| Refresh token | gets a new access token | Redis | one use, at most 1 hour |
| ID token | tells the web who signed in | Redis | used when signing in and out |
| Cookie `softhouse.session` | says which session is this browser's | the browser | until the browser is closed, at most 10 hours |

- **The cookie holds only the id of the session**, encrypted. It is closed to scripts (`HttpOnly`) and not sent with
  forms of other sites (`SameSite=Lax`).
- **It is always `Secure`**, unless `Login:RequireHttps` is false. That is set only in development, where there is no
  HTTPS.
- **What is in Redis is encrypted too**, with the keys of the web. A copy of Redis gives nobody a token.
- **The APIs cannot make tokens.** They know only the public key of Keycloak, so a broken API cannot pretend to be
  somebody.

## Renewing the access token

[`SessionTokens`](../src/web/SoftHouse.Web/Session/SessionTokens.cs) gives every call its token. With less than a minute
left it gets a new one first.

**A refresh token works once.** Keycloak answers with the next one. If an old one is used again, somebody may have stolen
it, and Keycloak ends the whole session. Two tabs renewing at once would look exactly like that, so a lock in Redis lets
only one of them do it, and the others wait for the result.

## How an API checks a token

The web sends the access token with every call, as `Authorization: Bearer ...`. The gateway passes it on without checking
it, and each API checks it by itself. `Sales.Api` and `Operations.Api` send each other no tokens: between them there are
only events on RabbitMQ.

An API knows no secret for this, only the public address of Keycloak:

```json
"Jwt": {
  "Authority": "http://localhost:5125/realms/softhouse",
  "RequireHttps": false
}
```

It finds the rest by itself:

```mermaid
sequenceDiagram
    autonumber
    participant W as Web
    participant A as API
    participant K as Keycloak
    W->>A: the first call with a token, through the gateway
    A->>K: GET Authority + /.well-known/openid-configuration
    K-->>A: the issuer and the address of the keys
    A->>K: GET the keys
    K-->>A: public keys, each with its kid
    A->>A: checks the token with the key it names
    A-->>W: the answer
    W->>A: the next call
    A->>A: checks with the key it remembers
    A-->>W: the answer
```

| What is checked | Against |
|---|---|
| the signature, RS256 only | the public key whose `kid` is in the header of the token |
| `iss`, who made the token | `Jwt:Authority`, exactly the same text |
| `aud`, for whom it is | `Jwt:Audience`, by default `softhouse-api` |
| `exp`, until when | the clock, with 30 seconds of tolerance (`Jwt:ClockSkew`) |

- A missing or wrong token is a 401, a missing role a 403.
- The keys stay in memory and are read again from time to time, so a short break of Keycloak does not stop the APIs. When
  Keycloak starts to sign with a new key, the API meets an unknown `kid` and reads the keys again. Nothing has to be set
  or restarted.
- The description and the keys are public on purpose: a public key can check a signature but not make one.

The address is set in one place for each way of running, and the web gets the same one as `Login:Authority`:

| How it runs | Where `Jwt:Authority` comes from | Keycloak |
|---|---|---|
| `aspire run` | [`AppHost.cs`](../src/platform/SoftHouse.AppHost/AppHost.cs) sets `Jwt__Authority` | `localhost:5115` |
| `infrastructure/start.sh` and `dotnet run` | `appsettings.Development.json` of each API | `localhost:5125` |
| the production compose file | `LOGIN_AUTHORITY` in its `.env` | a provider of your own, over HTTPS |

**The address must be the same for the browser, the web and the APIs.** Keycloak writes the address it was asked at into
the token as `iss`. An API that knows it under another one, such as the name of a container, answers 401 although the
signature is right. When an API cannot reach the public address, leave that in `Jwt:Authority` and put the full internal
address of the description, with `/.well-known/openid-configuration`, into `Jwt:MetadataAddress`.

## The end of a session

| What happens | When it stops working |
|---|---|
| **Sign out** | this browser at once, its other open tabs within a minute |
| **Sign out everywhere** | all browsers of the person: at once for a new page, within a minute for an open one |
| Nobody asks the API for anything for an hour | with the next click |
| 10 hours since signing in | with the next click |
| An administrator blocks the person, or ends the session in Keycloak | with the next renewal, after 10 minutes at most |
| An administrator takes away a role | in the API after 10 minutes at most; the menu changes after signing in again |

- An open page asks once a minute whether its session still exists
  ([`SessionWatch`](../src/web/SoftHouse.Web/Session/SessionWatch.cs)).
- Signing out also ends the session in Keycloak. Otherwise Keycloak would sign the person in again without a password.
- **An access token that was already given out is valid until its 10 minutes are up.** The APIs keep no list of
  cancelled tokens: both would have to ask a common store with every request. A stolen token would work that long, but
  it never leaves the servers.

## The connection to Redis

Only the web uses Redis. The address and the password are one setting, `ConnectionStrings:Redis`:

| How it runs | Where the value comes from |
|---|---|
| `aspire run` | Aspire picks the port and passes the whole value; the password is the parameter `redis-password` |
| `infrastructure/start.sh` and `dotnet run` | [`appsettings.Development.json`](../src/web/SoftHouse.Web/appsettings.Development.json) of the web, `localhost:6389` |
| the production compose file | `redis:6379` inside Docker's network, with `REDIS_PASSWORD` from its `.env` |

`RedisPort` and `RedisPassword` in `infrastructure/.env` change only the container. The web does not read that file, so
give it the same values in the variable `ConnectionStrings__Redis`.

- One connection serves the whole web. It starts without Redis too, and connects when Redis is there.
- Without Redis nobody can sign in, and a new page treats everybody as signed out. An open page stays, but its calls
  fail.
- The connection has no TLS. For a Redis on another machine add `,ssl=true` to the value.

| Key | What is in it | How long |
|---|---|---|
| `softhouse:session:{id}` | the session with its tokens, encrypted | an hour after the last renewal or sign-in, at most 10 hours in all |
| `softhouse:session-lock:{id}` | who is renewing the access token now | 30 seconds at most |
| `softhouse:user-sessions:{userId}` | the ids of a person's sessions, for "Sign out everywhere" | 10 hours after the last sign-in |

## Where the code is

In the web, [`src/web/SoftHouse.Web`](../src/web/SoftHouse.Web):

| File | What it does |
|---|---|
| `Session/SetupLogin.cs` | connects everything: the cookie, OpenID Connect, Redis |
| `Session/LoginSettings.cs` | the address of Keycloak, the secret, the times, whether HTTPS is required |
| `Session/SessionStore.cs` | the sessions in Redis: writing, reading, encrypting, the lock |
| `Session/SessionTokens.cs` | renews the access token, ends all sessions of a person |
| `Session/CircuitToken.cs` | gives the token to the API client, for every call |
| `Session/SessionWatch.cs` | checks whether the session of an open page still exists |
| `Features/SignIn/SignInEndpoints.cs` | `/auth/sign-in`, `/auth/sign-out`, `/auth/sign-out-everywhere`, and the two paths back from Keycloak |
| `Components/ToSignIn.razor` | sends a page whose session has ended to sign in |
| `Components/Ui/ApiComponent.cs` | notices the end of a session when a page calls the API |

In the APIs, [`src/platform/SoftHouse.Hosting/Auth`](../src/platform/SoftHouse.Hosting/Auth):

| File | What it does |
|---|---|
| `AuthSetup.cs` | checks every token; an endpoint without a policy of its own still needs a signed-in person |
| `JwtSettings.cs` | who has to have made the token, and for whom |
| `AppUserAuthenticated.cs` | the signed-in person and their organization, for the endpoints |

The tests with a real Keycloak and Redis are in
[`SoftHouse.IntegrationTests.Login`](../src/tests/SoftHouse.IntegrationTests.Login).

## The look of the sign-in page

The page is Keycloak's own with the look of the web, in
[`infrastructure/keycloak/themes/softhouse`](../infrastructure/keycloak/themes/softhouse/login):

| File | What is in it |
|---|---|
| `theme.properties` | which theme it is based on (`keycloak.v2`), and the list of the demo accounts |
| `resources/css/softhouse.css` | colours, fonts, two columns |
| `messages/messages_en.properties` | the texts |
| `footer.ftl` | the demo accounts under the form, with their password |

No page of Keycloak is copied, so its new version brings its own fixes. After a change reload the page: in development
Keycloak reads the files again each time.

## Recipes

### Get a token for curl

The client `softhouse-cli` gives a token for a name and a password. It exists only in the demo realm.

```bash
token() {
  curl -s http://localhost:5115/realms/softhouse/protocol/openid-connect/token \
    -d grant_type=password -d client_id=softhouse-cli -d username="$1" -d password=demo | jq -r .access_token
}

curl http://localhost:5113/api/sales/clients -H "Authorization: Bearer $(token mia)"
```

In the API docs (http://localhost:5113/scalar) paste the same token as the Bearer token.

### Change the password of the accounts

Change `DemoUserPassword` in `infrastructure/.env` and start again. The value goes into a JSON file as it is, so no
quotes or backslashes.

### Add a person

Sign in as `ada` and open **People** in the menu:

1. **Add a person**: name, e-mail and roles. Their account is `Pending` and turns `Ready` in a moment.
2. **New password** next to them. It is shown once; give it to the person.
3. They sign in with the e-mail and choose their own password.

When they leave, **Block** in the same row stops them from signing in, and **Unblock** lets them in again.

The same from the command line, with `token` from the recipe above:

```bash
people=http://localhost:5113/api/delivery/people
as_ada=(-H "Authorization: Bearer $(token ada)" -H "Content-Type: application/json")

id=$(curl -s "${as_ada[@]}" $people \
  -d '{"displayName":"Bob Example","email":"bob@example.com","roles":["Developer"]}' | jq -r .personId)
curl -s "${as_ada[@]}" $people/$id                              # "account": "Ready" after a moment
curl -s "${as_ada[@]}" -X POST $people/$id/temporary-password   # give it to Bob
```

Bob signs in with the e-mail. Keycloak has no volume in development, so after a restart his account is gone while the
person stays; changing him (`PUT`, also with the same values) opens it again. In the same way a blocked demo person can
sign in again after a restart, until you save any change of them.

### Add a demo account

1. Add the person to [`demo-users.json`](../src/platform/SoftHouse.Seed/demo-users.json). Operations puts them in its
   database at the next start; a person already there is not changed.
2. Add them with the same `id` to `users` in the
   [realm file](../infrastructure/keycloak/softhouse-realm.json), and to the list in
   [`RealmTests`](../src/tests/SoftHouse.IntegrationTests.Login/RealmTests.cs).
   For a button on the sign-in page, add them to `demoAccounts` in `theme.properties` as well.
3. Run `dotnet test src/tests/SoftHouse.IntegrationTests.Login`. It fails when the two files differ.

### Something does not work

| What you see | Where to look |
|---|---|
| compose says `add it to .env` | an older `infrastructure/.env`: copy the missing lines from `.env-sample` |
| "Invalid parameter: redirect_uri" | the web runs under another address than `WebAddress`, or `web-address` in Aspire |
| the API answers 401 to a new token | `Jwt:Authority` of the API is not exactly the `iss` in the token ([why](#how-an-api-checks-a-token)) |
| signed out after every restart | expected: Redis and Keycloak start empty |
| signed out after a new version of the web | the volume with its keys, `web-keys`, is missing |

## Before production

`aspire publish` leaves Keycloak and the demo accounts out. A deployment brings its own identity provider:

- `LOGIN_AUTHORITY` and `WEB_CLIENT_SECRET` in the `.env` of the compose file name it. The address has to be HTTPS, and
  the same one for the browser, the web and the APIs.
- It has to send `sub`, `name`, `org` and `role`, with the audience `softhouse-api` in the access token. The client
  `softhouse-web` in the realm file shows the settings, including the two addresses to come back to.
- "Sign out everywhere" uses a feature of Keycloak. With another provider it ends the sessions here, but that provider
  may let the other browsers in again without a password.
- The proxy in front of the web has to send `X-Forwarded-Proto`. `WEB_TRUSTED_PROXIES` says from which networks it is
  believed.
- **To open accounts Operations needs Keycloak**, with the client `softhouse-accounts` as in the realm file: the scope
  `kc-admin-api`, the right `manage-users`, the attribute `person_id` sent as `sub`, and `editUsernameAllowed`. Its secret
  is `ACCOUNTS_CLIENT_SECRET`. Left empty, or with another provider, people are added without accounts (`External`), and
  somebody has to open them there.
- **The first organization and its administrator** are added by hand, once, with the next command. The demo ones are not
  there in a deployment, and without an administrator nobody could add people.

### The first organization

On the server, next to the compose file and after the first `docker compose up -d`:

```bash
docker compose run --rm operations-migrator first-organization \
  --organization-name "Example House" --admin-name "Ann Example" --admin-email ann@example.com
```

It opens the account in Keycloak and shows a password, this one time and only on the screen. Ann signs in with the
e-mail, chooses her own password and adds everybody else under **People**.

- **It failed**, because Keycloak did not answer or refused the e-mail: correct the cause and run it again, also with
  other values.
- **It worked already**: it says so and changes nothing. A password lost before the first sign-in is set again in
  Keycloak's console.
- **Without `ACCOUNTS_CLIENT_SECRET`** it opens no account. It shows the `sub`, `org` and `role` that the tokens of the
  administrator have to carry, for whoever opens it at the provider.
