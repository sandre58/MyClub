# Getting started

From a clone to Play'Up running in the browser with sample data. Run every command from the repository root.

## 1. Install

- Git
- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) (version in [`global.json`](../../global.json))
- [Node.js 22](https://nodejs.org/) with npm
- PostgreSQL 18, either through [Docker Desktop](https://www.docker.com/products/docker-desktop/) or [without Docker](#without-docker)

```bash
git clone https://github.com/sandre58/MyClub.git
cd MyClub
```

## 2. Start the database and the Host

With Docker (running):

```bash
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --setup
```

Without Docker, after [preparing PostgreSQL](#without-docker):

```bash
dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --setup --no-docker
```

The command creates what is missing (database, User Secrets, migrations), seeds the `ligue-1` sample competition into an empty database and runs the Host on `http://localhost:5287`. Running it again deletes nothing. Leave this terminal open. Details and options: [one-command setup](local-persistence.md#one-command-setup).

## 3. Start the web app

In a second terminal:

```bash
npm ci
cd src/PlayUp/web
npm run dev
```

Open <http://localhost:5173/>: the sample competition is in the list.

To check the Host alone, open <http://localhost:5287/health/ready>.

## Without Docker

Any running PostgreSQL 18 works. The setup connects to `127.0.0.1:5432` as user `myclub`, which must be allowed to create databases, and takes the password from `PGPASSWORD` or a masked prompt.

On Windows, without admin rights:

1. Download the **Windows x64 binaries zip** for PostgreSQL 18.x from <https://www.enterprisedb.com/download-postgresql-binaries> (no installer, no Windows service) and extract it to `%LOCALAPPDATA%\pgsql18` (outside the repository).
2. Initialise the cluster once (prompts for the `myclub` password):

   ```powershell
   $pg = "$env:LOCALAPPDATA\pgsql18\pgsql\bin"
   & "$pg\initdb.exe" -D "$env:LOCALAPPDATA\pgsql18\data" -U myclub -A scram-sha-256 -E UTF8 --pwprompt
   ```

3. Start it (after each reboot; listens on `localhost:5432` only) and stop it when done:

   ```powershell
   & "$pg\pg_ctl.exe" -D "$env:LOCALAPPDATA\pgsql18\data" -l "$env:LOCALAPPDATA\pgsql18\pg.log" start
   & "$pg\pg_ctl.exe" -D "$env:LOCALAPPDATA\pgsql18\data" stop
   ```

Then go back to [step 2](#2-start-the-database-and-the-host). Integration tests can use the same server: [integration tests without Docker](local-persistence.md#integration-tests-without-docker).

## Next

- Something fails: [troubleshooting](troubleshooting.md)
- Other sample data: [seed catalog](seed-catalog.md)
- How the code is organised: [architecture](../architecture.md)
- Contributing: [CONTRIBUTING.md](../../CONTRIBUTING.md)
