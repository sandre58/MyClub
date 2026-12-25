# Local persistence environment

Reference for the **local PostgreSQL** used by day-to-day Host work, and how it differs from automated tests and the **Development Workspace** (DevRunner).

To start the application for the first time, follow [getting started](getting-started.md). Seeded data: [seed catalog](seed-catalog.md). Common failures: [troubleshooting](troubleshooting.md).

Product vision and architecture decisions live in **Notion**. This document is the Git-side bootstrap for the local database.

## One-command setup

```bash
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --setup
```

It needs the .NET SDK and either Docker or a running PostgreSQL 18:

1. Creates `.env` with a random password if it is missing, then runs `docker compose up -d --wait`.
2. Creates the database if it is missing.
3. Writes the User Secrets `ConnectionStrings:PlayUp` and `ConnectionStrings:PlayUpDev` if they are missing. Configured values are kept.
4. Applies the Play'Up and Media migrations.
5. Seeds the `ligue-1` template if the database has no competition.
6. Runs the Host; `GET /health/ready` tells when it is ready.

| Option | Effect |
| :----- | :----- |
| `--no-docker` | Uses a PostgreSQL 18 that is already running. Without configured secrets, it connects to `127.0.0.1:5432` as `myclub`, with the password from `PGPASSWORD` or a masked prompt. |
| `--no-run` | Stops before running the Host. |
| `--reset` | Deletes the workspace data first (see **What `--reset` deletes**). |

Running it again deletes nothing without `--reset`. It refuses a database that is not local or whose name does not end with `_dev`, and `PlayUp` / `PlayUpDev` secrets that target different databases. If a server or an existing Docker volume rejects the password, put its password in `.env` (and in the User Secrets if they are set).

## Manual setup

The same steps as `--setup`, by hand with Docker:

1. Copy `.env.example` to `.env` and set a local password.
2. `docker compose up -d --wait`
3. Set both User Secrets (see [Configuration](#configuration)).
4. Apply both migrations (see [EF Core migrations](#ef-core-migrations-local-host-db)).
5. Optionally seed data with DevRunner (see [seed catalog](seed-catalog.md)).
6. `dotnet run --project src/PlayUp/MyClub.PlayUp.Host`

## Why Docker

Play'Up persists with **EF Core + PostgreSQL 18**. Local development uses **Docker Desktop** and **Docker Compose** so every developer gets the same PostgreSQL version, port layout, and volume strategy without installing PostgreSQL natively.

Docker is also used by the **Testcontainers** integration tests (including Development.Tests scenario/template seeds), which can instead run against your own server ([Integration tests without Docker](#integration-tests-without-docker)). Test databases are separate from the persistent Compose database (see below).

## Three PostgreSQL usages (do not mix)

| Usage | Purpose | Lifetime |
| :---- | :------ | :------- |
| **Docker Compose** | Develop against a real DB (`myclub_dev`; DevRunner requires a `*_dev` name) | Survives `docker compose down` |
| **Testcontainers** | Integration tests (default) | Destroyed after fixture |
| **External test server** | Integration tests without Docker (`MYCLUB_TEST_POSTGRES`) | Temporary databases, dropped after fixture |
| **Fake connection strings** | Mapping/DI unit tests without opening a connection | Never connect |

## Local stack (facts)

| Item | Value |
| :--- | :---- |
| Compose file | `compose.yml` |
| Image | `postgres:18` |
| Host port | `127.0.0.1:5432` (this machine only) |
| Dev Workspace DB | name **must** end with `_dev` (e.g. `myclub_dev`) |
| Host connection | User Secrets `ConnectionStrings:PlayUp` |
| Media connection (optional) | User Secrets `ConnectionStrings:Media` (defaults to PlayUp string; schema `media`) |
| DevRunner connection | User Secrets `ConnectionStrings:PlayUpDev` |
| DevRunner Media connection (optional) | Same `ConnectionStrings:Media` secret (defaults to `PlayUpDev` string) |

### Configuration

```bash
dotnet user-secrets set "ConnectionStrings:PlayUp" "Host=localhost;Port=5432;Database=myclub_dev;Username=myclub;Password=…" --project src/PlayUp/MyClub.PlayUp.Host
dotnet user-secrets set "ConnectionStrings:PlayUpDev" "Host=localhost;Port=5432;Database=myclub_dev;Username=myclub;Password=…" --project src/PlayUp/MyClub.PlayUp.DevRunner
```

The Host and DevRunner share one User Secrets store: with a separate Media database, set `ConnectionStrings:Media` once.

### What `--reset` deletes

- The `PlayUpDev` database is dropped, created again and migrated.
- Media rows are deleted. A separate Media database is migrated and keeps its other content.
- Media files are deleted from `Media:StorageRoot`.

Safety checks, all run before anything is deleted:

- The `PlayUpDev` and Media databases must have a name ending in `_dev` and a local host.
- The media folder may only hold files named by Media (`{32 hex characters}.png|jpg|webp`). Any other file or any subfolder makes DevRunner refuse the reset. `.DS_Store`, `Thumbs.db` and `desktop.ini` are ignored and left in place.

Reset is refused unless the DB name ends with `_dev`, the host is localhost/loopback, and the environment is not Production. Host has **no** reset/seed capability.

Compose creates `myclub_dev` when it initialises the volume (`POSTGRES_DB` in `.env`). If your volume was initialised with another name, set `POSTGRES_DB=myclub_dev` in `.env` and create the database once:

```bash
docker compose exec postgres psql -U myclub -d postgres -c "CREATE DATABASE myclub_dev;"
```

### Integration tests without Docker

Set `MYCLUB_TEST_POSTGRES` to the connection string of a running PostgreSQL server. Each fixture then creates its own `myclub_test_*` databases on it and drops them when it ends, instead of starting a container:

```powershell
$env:MYCLUB_TEST_POSTGRES = "Host=localhost;Port=5432;Database=postgres;Username=myclub;Password=…"
dotnet test
```

The database named in the connection string is only used to create and drop the test databases. Without the variable, the tests use Testcontainers as usual; CI does not set it.

Limits:

- Use PostgreSQL 18, the version of the containers and of CI.
- The account must be a superuser, as in the containers: some tests change server parameters or terminate sessions. The `myclub` account created by `initdb` in [getting started](getting-started.md#without-docker) is one.
- All test processes share the server, so its `max_connections` applies to the whole run (the default, 100, is usual). If tests fail with `too many clients already`, raise it.
- A run that is stopped before the end leaves its databases behind. When no test is running, drop them with:

  ```powershell
  $pg = "$env:LOCALAPPDATA\pgsql18\pgsql\bin"
  "SELECT format('DROP DATABASE %I WITH (FORCE)', datname) FROM pg_database WHERE starts_with(datname, 'myclub_test_') \gexec" | & "$pg\psql.exe" -h localhost -U myclub -d postgres
  ```

## Unsupported legacy regulation JSON (Progression / FinalRanking)

Cup V1 Paths are **PairKey-only** (`SourcePairKey` = `BracketPair.PairKey`). There is **no** application migration, dual-read, or fallback from the former FixtureId-based path identity (`SourceFixtureId`, Guid `"N"` as PairKey).

Data produced under that old model is **outside the supported contract**. Loading or applying it fails explicitly.

For a local `*_dev` database that still holds such rows: **purge and reseed** with DevRunner (`--reset` + templates/scenarios). Do not add compatibility code in Host or Domain.

## EF Core migrations (local Host DB)

Restore the local tool first (`dotnet tool restore` — see `.config/dotnet-tools.json`).

Apply pending migrations (Play’Up context). The Host is the startup project so connection strings / User Secrets resolve; it references two DbContexts, so every `dotnet ef` command names one with `--context`:

```bash
dotnet ef database update --context PlayUpDbContext --project src/PlayUp/MyClub.PlayUp.Infrastructure --startup-project src/PlayUp/MyClub.PlayUp.Host
```

Media (schema `media`):

```bash
dotnet ef database update --context MediaDbContext --project src/Media/MyClub.Media.Infrastructure --startup-project src/PlayUp/MyClub.PlayUp.Host
```

**EF Core 11:** create a migration and apply it in one step with `--add` (name required as the migration argument):

```bash
dotnet ef database update MigrationName --add --context PlayUpDbContext --project src/PlayUp/MyClub.PlayUp.Infrastructure --startup-project src/PlayUp/MyClub.PlayUp.Host
```

Use `--add` only when you intentionally create a new migration; day-to-day “bring my local DB up to date” remains plain `database update` without `--add`.

Runtime note (no code change required): projects targeting `net11.0` use the .NET 11 runtime-async implementation by default.

## Useful commands

| Command | Purpose |
| :------ | :------ |
| `docker compose up -d --wait` | Start PostgreSQL and wait until it accepts connections |
| `dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --reset --scenarios groups:running` | Reset + seed |
| `dotnet test --filter Category!=Integration` | Fast suite |
| `dotnet test` | Full suite (Docker required for Integration) |
