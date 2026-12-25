# Publishing the Host with the web client

Outside development, one process is enough: the published Host serves the web client and the API. Day-to-day work keeps the Vite server ([getting started](getting-started.md)).

## Build and publish

From the repo root, after `npm ci`:

```bash
(cd src/PlayUp/web && npm run build:delivery)
```

```bash
dotnet publish src/PlayUp/MyClub.PlayUp.Host -c Release -o <empty folder> -p:PlayUpWebDist="$PWD/src/PlayUp/web/dist"
```

- `build:delivery` leaves the development routes out, even when a local `.env*` file or the shell enables them. Do not package the output of `npm run build`.
- `PlayUpWebDist` copies the build into the `wwwroot` folder of the publish output. The publish fails if the folder has no `index.html` or contains the development routes. A relative path is resolved from the Host project folder.
- Without `PlayUpWebDist`, `dotnet build` and `dotnet publish` do not need Node and the Host serves the API only.
- Publish into an empty folder: files of an earlier web build are not removed.

`.github/scripts/verify-delivery.sh` runs these two steps and checks the result; CI runs it in the Host and PostgreSQL job.

## Run

Start the Host **from the publish folder**: `wwwroot`, `appsettings*.json` and relative paths are resolved from the current folder.

```bash
ASPNETCORE_ENVIRONMENT=Production Media__StorageRoot=<full path> dotnet MyClub.PlayUp.Host.dll --urls http://127.0.0.1:5287
```

The connection strings come from the environment (`ConnectionStrings__PlayUp`, `ConnectionStrings__Media`); User Secrets are not read in Production. The Host does not apply migrations: run the [bundles](#database-migrations) first. Keep it on loopback ([host exposure](host-exposure.md)).

**Media files:** in Production, `Media__StorageRoot` must be a full path outside the publish folder, or the Host refuses to start ([data outside the installation](#data-outside-the-installation)).

A warning `No web client in …` at startup means that the Host found no `wwwroot/index.html`.

## Database migrations

Each database context has an EF Core migration bundle: an executable that creates or updates the database without the .NET SDK or runtime.

```bash
dotnet tool restore
bash build/build-migration-bundles.sh <runtime identifier, such as win-x64 or linux-x64> <output folder>
```

Stop the Host, back up the data, then run `efbundle-playup` and `efbundle-media` with the same environment variables as the Host (`ConnectionStrings__PlayUp`, and `ConnectionStrings__Media` for a separate Media database). Prefer the variables to the `--connection` option, which shows the password in the process list and does not replace `ConnectionStrings__PlayUp`.

There is no down migration: to go back, install the previous version and restore the backup taken before the update. `/health/ready` answers **503** while a migration is pending, and when the database holds a migration that the application does not know.

## Data outside the installation

An update replaces the installation folder. Keep these outside it:

| Data | Setting |
| :--- | :------ |
| PostgreSQL data | The server's data folder or volume |
| Media files | `Media__StorageRoot`, a full path. In Production the Host refuses to start otherwise |
| Secrets (connection strings) | Environment variables, loaded from a file that only the user can read |

The database and the media folder form one set: back them up and restore them together. The media purge deletes files that have no database row.

## What the Host serves

| Request | Answer |
| :------ | :----- |
| `/api/…`, `/health`, `/health/ready` | API and health probes; an unknown route is a `404` problem details |
| `GET` or `HEAD` on a path without extension | `index.html` (`Cache-Control: no-cache`), so a deep link opens the page |
| File under `/assets/` | The file, cached for good (its name carries a content hash) |
| Other file | The file (`Cache-Control: no-cache`) |
| Missing file | `404` problem details |
