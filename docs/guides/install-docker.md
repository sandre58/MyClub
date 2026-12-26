# Install with Docker

For a Windows machine with Docker Desktop. The stack in [`deploy/docker/`](../../deploy/docker/) is separate from the development `compose.yml`: its own project name (`playup-prod`), volumes and port.

## Start

From a clone of the repository, in `deploy\docker`:

```bat
.\playup.cmd start -Build
```

`-Build` builds the image from the clone; leave it out to start the image already built. The application is then on <http://127.0.0.1:5290>.

On a new installation, `start` creates the settings file and the database. It never migrates an existing database: if a new version needs a migration, `start` reports that the application is not ready and stops it. The data is unchanged, so go back to the previous version: check it out and run `start -Build` again.

```bat
.\playup.cmd stop
```

## What is kept

| Data | Location |
| :--- | :--- |
| Database | Volume `playup-prod-db` |
| Media files | Volume `playup-prod-media` |
| Database password | `%LOCALAPPDATA%\PlayUp\docker.env` |

Keep `docker.env`: the database keeps the password it was created with. `docker compose down --volumes` deletes the data.

To use another port, add `PLAYUP_PORT=<port>` to `docker.env`.

## Exposure

The application is published on `127.0.0.1` only and PostgreSQL is not published ([host exposure](host-exposure.md#container)).
