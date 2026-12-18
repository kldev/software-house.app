# Guide: signing in

How people sign in, which demo accounts there are, and what happens to the tokens. Keycloak signs people in, the web
keeps their session in Redis, and each API checks every token by itself. The rest of the web is in [its guide](web.md).

- [The demo accounts](#the-demo-accounts)
- [The addresses](#the-addresses)
- [How signing in works](#how-signing-in-works)
- [Three tokens and a cookie](#three-tokens-and-a-cookie)
- [Renewing the access token](#renewing-the-access-token)
- [The end of a session](#the-end-of-a-session)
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
[`demo-users.json`](../src/platform/SoftHouse.Hosting/demo-users.json), from which the APIs know their names. A test
signs in as everybody and compares the two files.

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

## The end of a session

| What happens | When it stops working |
|---|---|
| **Sign out** | this browser at once, its other open tabs within a minute |
| **Sign out everywhere** | all browsers of the person: at once for a new page, within a minute for an open one |
| Nobody asks the API for anything for an hour | with the next click |
| 10 hours since signing in | with the next click |
| An administrator ends the session or blocks the account in Keycloak | with the next renewal, after 10 minutes at most |
| An administrator takes away a role | in the API after 10 minutes at most; the menu changes after signing in again |

- An open page asks once a minute whether its session still exists
  ([`SessionWatch`](../src/web/SoftHouse.Web/Session/SessionWatch.cs)).
- Signing out also ends the session in Keycloak. Otherwise Keycloak would sign the person in again without a password.
- **An access token that was already given out is valid until its 10 minutes are up.** The APIs keep no list of
  cancelled tokens: both would have to ask a common store with every request. A stolen token would work that long, but
  it never leaves the servers.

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

### Add an account

1. Add the person to [`demo-users.json`](../src/platform/SoftHouse.Hosting/demo-users.json).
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
| the API answers 401 to a new token | `Jwt:Authority` of the API is not exactly the `iss` in the token |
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
- **The people are still a file.** The APIs know names and roles of team members from `demo-users.json`. Real users need
  another source behind `IUserSnapshotRepository`.
