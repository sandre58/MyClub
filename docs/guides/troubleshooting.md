# Troubleshooting

Common local failures. First run: [getting started](getting-started.md).

## Docker is missing or not running

Setup reports `'docker' was not found` or `'docker compose up' failed`. Start Docker Desktop, or use your own PostgreSQL 18 with `--setup --no-docker` ([without Docker](getting-started.md#without-docker)).

Integration tests also need Docker. Without it, set `MYCLUB_TEST_POSTGRES` ([integration tests without Docker](local-persistence.md#integration-tests-without-docker)) or run `dotnet test --filter Category!=Integration`.

## Port 5432 is already in use

`docker compose up` fails with `port is already allocated` or `address already in use`: another PostgreSQL, often a local service or a container from another project, holds the port. Either stop it, or, if it is a PostgreSQL 18 you want to use, run the setup with `--no-docker`.

## PostgreSQL rejects the password

A server, or an existing Docker volume, keeps the password it was initialised with, even after `.env` changes. Put that password in `.env` and, if they are set, in the [User Secrets](local-persistence.md#configuration).

If the password is lost and the local data can go, `docker compose down -v` deletes the volume. **This erases the local database.**

## PostgreSQL is not reachable

Start Docker, or your own server (portable install: `pg_ctl ... start`, needed after each reboot), then run the setup again.

## Missing migrations

The Host starts but `/health/ready` returns 503, or requests fail on a missing table or column, typically after pulling changes. The Host log gives the cause. It never migrates on startup: stop it, then run the [setup](getting-started.md#2-start-the-database-and-the-host) again, or apply both [migrations](local-persistence.md#ef-core-migrations-local-host-db) by hand.

`Database has migrations unknown to this application` means that the database comes from another version of the code, for example after switching to an older branch. Go back to that version, or [reset the local data](local-persistence.md#what---reset-deletes).

## Setup refuses the database

The database must be local and its name must end with `_dev`, and the `PlayUp` and `PlayUpDev` User Secrets must target the same one. Fix or remove the [User Secrets](local-persistence.md#configuration).

With Docker and **no** configured User Secrets, `--setup` builds the connection string from `.env` (`POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`). An existing `.env` with `POSTGRES_DB=myclub` (without the `_dev` suffix) is refused the same way as a misconfigured secret.

## `.env` password and User Secrets out of sync

When `--setup` uses Docker, an existing `.env` is left unchanged and a missing `.env` is created with a new random `POSTGRES_PASSWORD`. A **new** Compose volume initialises PostgreSQL with that password. Setup only writes User Secrets that are still missing; passwords already stored in `ConnectionStrings:PlayUp` or `ConnectionStrings:PlayUpDev` are **not** updated.

After `docker compose down -v`, a fresh volume, or a new clone with an old User Secrets store, you can end up with PostgreSQL using the password from `.env` while the Host still uses another password from User Secrets. Symptoms match [PostgreSQL rejects the password](#postgresql-rejects-the-password).

To realign:

1. Put the password that the volume actually uses into `.env` (for a brand-new volume, read `POSTGRES_PASSWORD` from the `.env` that setup just created).
2. Update both secrets to the same connection string (including that password), or clear the Play'Up connection secrets and run `--setup --no-run` so setup writes them again from `.env`.

## Build fails on locked DLLs

`MSB3026` / `MSB3027` (file locked by `MyClub.PlayUp.Host`): a Host is still running and the build cannot overwrite its files. The old process keeps serving, so the page can look fine while the build failed. Stop the Host (Ctrl+C or the IDE stop button; on Windows, end `MyClub.PlayUp.Host` in Task Manager), then build again.

## Port 5287 is already in use

Another Host is still running. Stop it as above.

## The web page loads but shows API errors

The Host is not running or not ready: check <http://localhost:5287/health/ready>. If the Host listens elsewhere, set `VITE_API_PROXY_TARGET` ([web README](../../src/PlayUp/web/README.md#dev)).
