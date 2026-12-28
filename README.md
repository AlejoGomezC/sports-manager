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
reachable and 503 otherwise. No application schema is created at startup.

`docker compose stop postgres` stops PostgreSQL without removing its named
volume. The database name, user, and password initialize a new volume only;
changing the environment file does not update an existing database.
