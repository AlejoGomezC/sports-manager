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
in, a generic error for incorrect credentials, arrival at **Resumen** after valid
sign-in, persistence on refresh, and return to Sign in on logout. Try a direct
navigation to **Resumen** after logout and repeat the form checks on a narrow
viewport and with the persisted dark theme.

### Member Management acceptance checks

Apply the migrations before starting the API. The directory migration enables
PostgreSQL's standard `unaccent` extension; install it on the server and use a
migration role with permission to enable it. Before upgrading an existing
database, take a backup. The contact migration preserves legacy information and
cannot be reversed losslessly into the old schema; restore the backup if you
need to roll back. Review legacy document types that could not be mapped to a
unique allowed code before editing those records.

Sign in and open **Deportistas** to search and filter the roster, manage active
status, and open profiles. Contact details are shared across linked athletes;
kinship and guardian, primary, payment, and emergency responsibilities are
specific to each link. Payment contact does not create an obligation. A
profile photo is optional (JPEG or PNG, up to 2 MiB).

Use **Horario semanal de entrenamiento** in a profile to manage recurring slots. Times are
local to the club. Frequency counts slots, and weekly duration sums their
length. Directory indicators describe the entire roster; the result count
reflects the current filters. When days and times are both selected, at least
one slot must match a selected day and overlap the time range.
Exclude directory query strings from deployment access logs; search terms
may contain document numbers or contact details.

Use the same isolated fictional administrator fixture as the authentication
checks. The member tests create fictional athletes and guardians; use only
a local test database. From the repository root:

```sh
node --test apps/api/tests/members.test.mjs apps/api/tests/directory.test.mjs
```

### Financial Foundations acceptance checks

Apply the migrations to the isolated administrator fixture above, then run:

```sh
node --test apps/api/tests/finances.test.mjs
```

Back up an existing database before upgrading. The financial migration has
no destructive downgrade; restore the pre-upgrade backup if rollback is needed.

In the browser, sign in and open **Finanzas → Planes**. Create a weekend plan
with an initial COP 190,000 rate, edit its suggested schedule, and assign it
to two fictional athletes through their **Deportistas** profiles. Give a third
athlete a COP 285,000 custom rate and leave another unconfigured. Schedule a
COP 240,000 plan rate for tomorrow; verify the impact count before saving,
both rate records afterward, and the current rate still shown in each
assigned profile. Edit an athlete's actual training schedule independently.
Archive the plan and confirm that existing assignments remain readable and
new assignments cannot select it. Check the pages in light and dark modes,
at a narrow viewport and with keyboard navigation. The financial **Resumen**
and **Movimientos** destinations are still planned.

#### Financial domain boundaries

Finances owns plans, dated plan rates and dated membership configuration.
Members owns athlete identity, enrollment, status and the actual schedule.
The membership relationship references the existing athlete identifier;
membership creation checks identity through the Members contract. The
migration is additive: an athlete with no configuration history is
unconfigured. A dated configuration selects one plan, one custom rate, or
neither, so clearing a membership does not erase past terms.

Effective dates are civil dates in America/Bogota. The latest applicable
entry on or before the reference date wins. New entries use today or a future
date; a conflicting entry for the same date is rejected instead of replacing
history. Plan creation uses a client-generated identifier so a retry cannot
create another plan. Rates are in COP, stored as
`numeric(14,2)` / .NET `decimal`. Entered amounts must be positive and
exact to two decimal places; the API rejects excess precision instead of
rounding it. Proration and its rounding rule belong to the billing milestone.
Plan archive preserves the plan and all references; it only closes the plan
to new assignments. Changing terms does not change the training schedule.

Only membership configuration needs tables now. The later billing milestone
will own the following distinct records rather than deriving historical
financial data from current membership or status:

- **Charge:** one per athlete and billing period, with immutable snapshots of
  the agreed amount, currency, due date and applicable membership terms;
  preserve proration inputs and any approved adjustment rationale. A future
  charge already created for an advance payment occupies the same unique
  athlete-period key as automatically generated charges.
- **Payment transaction and allocations:** a transaction records cash once,
  on its receipt date. Each allocation references a whole charge; enforce at
  most one effective allocation per charge and atomically persist the
  transaction and all allocations. Reverse with linked, traceable records
  rather than deleting allocations or rewriting history.
- **Athlete lifecycle:** Members can retain effective participation periods
  and optional suspension return dates. Billing will ask Members for
  period eligibility rather than using today's status to infer past
  eligibility. Charge suspension is separate; athlete status changes do not
  erase obligations.
- **Other cash transactions:** introduce income, expenses, categories and
  corrections with their workflows. Calculate reporting totals from charge
  and cash transaction data on their respective time axes, not from repeated
  cash totals per allocation.

These later records are design boundaries, not tables or workflows in this
milestone. The [Sprint 03 roadmap](PRODUCT_ROADMAP.md#sprint-03--finances)
tracks open decisions and the gate for starting billing.

### Billing & Collections

Use **Finanzas → Recaudos** to select a billing month, review collection
progress and search for an athlete by name or document. **Registrar pago**
opens the same workflow as the entry point in an athlete profile. Select an
athlete and the periods, enter or reuse the exact total, select the receipt
date and method, then review before confirming. **Ver mensualidades** opens
a modal detail view without discarding the directory context; manual bulk
generation is under **Más acciones**.
The collection totals follow the selected billing period, not the receipt
date. A transaction covering three months is one receipt with three allocations.

- The API runs billing at startup and every 15 minutes in the background.
  It uses the America/Bogota date and processes uncompleted months in order.
  Each month and its checkpoint are committed together. A restart resumes
  from the checkpoint; concurrent jobs cannot duplicate athlete/month charges.
  Manual generation can revisit a past period. The global setting
  `Billing__DueDay` defaults to 15; in shorter months it is capped at month end.
- Regular billing checks status and the effective rate on the first of the
  month. Enrollment-month billing uses enrollment as the reference date.
  If the athlete has no rate then, their first configured rate within that
  enrollment month can be used without backdating the membership.
  Mid-month enrollments require individual confirmation: count all recurring
  slots in the month and all slots on or after the enrollment date, multiply
  the monthly rate by that ratio, and round once to COP cents, midpoint away
  from zero. Missing schedules and zero remaining slots require an explicit
  amount and reason or no charge. Late enrollment gives seven calendar days
  from enrollment. History before the migration's lifecycle baseline is not
  inferred; the baseline uses the current club month and preserves existing
  active/inactive states. A not-yet-issued historical proration uses the
  current recurring schedule; review the suggested amount before confirming.
- A suspension ends on its recorded return date, without a job rewriting
  the historical status. Athlete suspension or deactivation never changes
  existing charges. An individual unpaid obligation can be suspended with a
  reason; paid charges cannot be suspended. Treatment of already-paid future
  months, historical imports, and transaction categories remain PO decisions.
- Future charges and an as-yet unissued current charge can be created
  during payment from confirmed previews. They keep their agreed amount and due
  date. The payment and every allocation are written atomically. Retry with
  the same payment identifier to avoid issuing a duplicate receipt. Reversal
  workflows are not available in this milestone. The UI confirmation sends
  the previewed terms for each period; if they have changed, refresh the
  preview before confirming again.

Apply migrations explicitly before starting the updated API. Back up existing
data before the upgrade; restore the pre-upgrade backup if a rollback is needed.
Run the deterministic checks and isolated PostgreSQL API checks from the root:

```sh
dotnet run --file apps/api/tests/BillingRulesChecks.cs
node --test apps/api/tests/billing.test.mjs
```

To check the workflow in the browser, start directly from **Registrar pago**
for a configured athlete. Select this month and next month in one payment. Verify
the amounts and method before saving, a single receipt in the athlete profile,
and paid obligations in both monthly views. Schedule a higher plan rate for
that future month and check that the prepaid charge is unchanged. For a
mid-month entrant, assign a recurring schedule and confirm the calculated
proration, then try an adjustment with and without a justification.
