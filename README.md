# sports-manager

See the [Design System](DESIGN_SYSTEM.md) for the canonical visual and App Shell
specification.

See the [Product Roadmap](PRODUCT_ROADMAP.md) for MVP scope, sprint milestones,
and acceptance criteria.

## Local PostgreSQL development

Use Docker with Linux containers and the `docker compose` plugin. From the
repository root, copy `.env.example` to `.env` and set a unique local
`POSTGRES_PASSWORD`. The API does not load the Compose environment file.

```sh
docker compose config --quiet
docker compose up -d --wait postgres
```

Configure the API using the `ConnectionStrings__SportsDatabase` environment
variable in your local shell or IDE (do not save it in tracked settings). Use
`Host=127.0.0.1;Port=<POSTGRES_PORT>;Database=<POSTGRES_DB>;Username=<POSTGRES_USER>;Password=<POSTGRES_PASSWORD>`
with the values from your local configuration. Then run:

```sh
dotnet run --project apps/api/Sports.Api
```

At the URL printed by the API, `/health` checks liveness without contacting
PostgreSQL. `/health/ready` returns 200 when the configured database is
reachable and 503 otherwise. No application schema is created at startup; apply the migrations explicitly.

`docker compose stop postgres` stops PostgreSQL without removing its named
volume. The database name, user, and password initialize a new volume only;
changing the environment file does not update an existing database.

## Administrator authentication

With PostgreSQL running and the API connection string configured, apply the
migration using an account with migration permissions:

```sh
dotnet run --project apps/api/Sports.Api -- migrate
```

Provision the administrator once. Supply the email and a unique 15–128 character
password through protected environment variables for this command only. In
PowerShell from the repository root:

```powershell
$env:BootstrapAdmin__Email = Read-Host 'Administrator email'
$env:BootstrapAdmin__Password = [Net.NetworkCredential]::new('', (Read-Host 'Password' -AsSecureString)).Password
try {
    dotnet run --project apps/api/Sports.Api -- provision-admin
} finally {
    $env:BootstrapAdmin__Email = $null
    $env:BootstrapAdmin__Password = $null
}
```

Provisioning never replaces an existing account. The HTTP API exposes no
registration or password recovery. Start the API normally and run `npm start`
from `apps/web`; the Angular development server proxies `/api` to port 5174.
Start both on loopback for local HTTP development. Neither component needs CORS
for this workflow.

The login uses the built-in ASP.NET Core Identity password hasher and an
HttpOnly, SameSite=Strict cookie. An absolute eight-hour expiration applies
to both the cookie and the backing session. Logout revokes the PostgreSQL
session. Login and logout require antiforgery tokens; login attempts share a
process-local rate limit for the single administrator account. All API routes
require administrator authorization unless explicitly public.

For a deployed environment, serve Angular and proxy `/api` under the same HTTPS
origin, including HTTPS at the API or securely configured trusted forwarding
so ASP.NET Core recognizes the HTTPS request. Keep the default non-development
Secure cookie policy. Persist the ASP.NET Core Data Protection key ring in
protected storage so sessions survive process restarts. Use an API database
account with data access and no migration permissions. Before running multiple
API instances, use a shared protected key ring and enforce a shared login
rate limit at the ingress. Do not enable request-body or sensitive EF logging.

### Authentication acceptance checks

Use a dedicated local PostgreSQL fixture with a database name starting
`sports_auth_`, a fictional administrator (the test defaults to
`admin@example.test`) and the API running against that fixture. From the
repository root, set `SPORTS_AUTH_TEST_PASSWORD_FILE` to a local file outside
the repository containing only the fixture password, with no trailing newline.
Set `SPORTS_AUTH_TEST_DATABASE` to the fixture name to run the server-side
expiration test via Docker Compose; this test expires sessions in that fixture.
Optionally set `SPORTS_AUTH_TEST_URL` and `SPORTS_AUTH_TEST_EMAIL` to override
the defaults. Run on a fresh API instance or after the rate-limit window resets:

```sh
node --test apps/api/tests/authentication.test.mjs
```

In a browser, open the Angular URL while signed out. Verify redirection to Sign
in, a generic error for incorrect credentials, arrival at Overview after valid
sign-in, persistence on refresh, and return to Sign in on logout. Try a direct
navigation to Overview after logout and repeat the form checks on a narrow
viewport and with the persisted dark theme.

### Member Management acceptance checks

Apply the migrations before starting the API. Sign in and open **Members**
to register and edit athletes, open individual profiles, and manage guardian
links. Guardian details are shared across linked athletes; relationship,
primary contact, and payment contact are specific to each link. Payment
contact does not create an obligation. A profile photo is optional and can
be added, replaced, or removed from a saved profile (JPEG or PNG, up to 2 MiB).

Use the same isolated fictional administrator fixture as the authentication
checks. The member tests create fictional athletes and guardians; use only
a local test database. From the repository root:

```sh
node --test apps/api/tests/members.test.mjs
```
