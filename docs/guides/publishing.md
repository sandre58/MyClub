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
ASPNETCORE_ENVIRONMENT=Production dotnet MyClub.PlayUp.Host.dll --urls http://127.0.0.1:5287
```

The connection strings come from the environment (`ConnectionStrings__PlayUp`, `ConnectionStrings__Media`); User Secrets are not read in Production. The Host does not apply migrations ([local persistence](local-persistence.md)). Keep it on loopback ([host exposure](host-exposure.md)).

A warning `No web client in …` at startup means that the Host found no `wwwroot/index.html`.

## What the Host serves

| Request | Answer |
| :------ | :----- |
| `/api/…`, `/health`, `/health/ready` | API and health probes; an unknown route is a `404` problem details |
| `GET` or `HEAD` on a path without extension | `index.html` (`Cache-Control: no-cache`), so a deep link opens the page |
| File under `/assets/` | The file, cached for good (its name carries a content hash) |
| Other file | The file (`Cache-Control: no-cache`) |
| Missing file | `404` problem details |
