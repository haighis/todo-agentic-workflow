# Authentication configuration (ADR-006)

This folder owns the HTTP-level auth wiring: option records, post-OAuth
provisioning, and endpoint registration. The ADR owns the decisions; see
`Design/adr-006-authentication-and-multi-tenancy.md`.

## Configuration sections

| Section          | Type                    | Purpose |
|------------------|-------------------------|---------|
| `Auth:Auth0`     | `Auth0OAuthOptions`     | Auth0 tenant `Domain`, OIDC `ClientId` / `ClientSecret` |
| `Auth:Cookie`    | `CookieAuthOptions`     | Cookie lifetime, idle timeout, DP keys |
| `Cors:SpaOrigin` | string                  | Origin of the SPA (default `http://app.violet.local`) |

Google sign-in is configured **only** in the Auth0 dashboard (Google social
connection); the API exposes a single OIDC scheme (`Auth0`) and callback
`/signin-auth0`.

`Auth:Auth0` is validated on startup in non-Development / non-Test environments.

## Secret sources

**Local development** — use `dotnet user-secrets`, keyed per the
`UserSecretsId` in `Violet.Api.csproj`:

```bash
cd src/backend/Violet.Api
dotnet user-secrets set "Auth:Auth0:Domain"       "<tenant>.us.auth0.com"
dotnet user-secrets set "Auth:Auth0:ClientId"    "<auth0-application-client-id>"
dotnet user-secrets set "Auth:Auth0:ClientSecret" "<auth0-application-client-secret>"
```

**Kubernetes** — mount a `Secret` and expose the usual
double-underscore env-var form that ASP.NET Core's configuration binder
translates back into section paths:

| Env var                          | Configuration key           |
|----------------------------------|-----------------------------|
| `Auth__Auth0__Domain`            | `Auth:Auth0:Domain`         |
| `Auth__Auth0__ClientId`          | `Auth:Auth0:ClientId`       |
| `Auth__Auth0__ClientSecret`      | `Auth:Auth0:ClientSecret`   |
| `Auth__Cookie__DataProtectionKeyPath` | `Auth:Cookie:DataProtectionKeyPath` |
| `Cors__SpaOrigin`                | `Cors:SpaOrigin`            |

**Never commit real secrets.** `appsettings.Development.json` ships the
empty-string placeholders so the schema is visible; CI + Kubernetes
overlay the real values via env vars.

## Callback path

- Auth0: `/signin-auth0`

The Auth0 application must list the full `https://<host>/signin-auth0` URL as
an allowed callback.

## Data Protection

In production the cookie signing keys are persisted to the directory
named by `Auth:Cookie:DataProtectionKeyPath` (default `/data/keys`) so
that a pod restart does not invalidate every in-flight session. In
`Development` and `Test` environments the default in-memory key ring is
used — restarts log everyone out, but there is no volume to mount.
