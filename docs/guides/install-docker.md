# Install with Docker

For a Windows machine with Docker Desktop. The stack in [`deploy/docker/`](../../deploy/docker/) is separate from the development `compose.yml`: its own project name (`playup-prod`), volumes and port.

## Get a version

Download `playup-docker-X.Y.Z.zip` from the [releases](https://github.com/sandre58/MyClub/releases) and extract it. Run the commands below in its `docker` folder, **without `-Build`**: the image of the version is downloaded.

To run an unreleased version, use a clone of the repository, in `deploy\docker`, with `-Build`.

## Start

```bat
.\playup.cmd start -Build
```

`-Build` builds the image from the clone; leave it out to start the image already built. The application is then on <http://127.0.0.1:5290>.

While a restore is in progress, `restore-in-progress.txt` sits beside `docker.env`. Do not start the stack from Docker Desktop then: only `playup restore` is safe until that file is gone. `playup start` and the other commands refuse to run anyway, but a manual start can leave the database and media files inconsistent.

On a new installation, `start` creates the settings file and the database. It never migrates an existing database: if a new version needs a migration, `start` reports that the application is not ready and stops it. The data is unchanged, so run [`update`](#update) instead.

```bat
.\playup.cmd stop
```

## Back up

```bat
.\playup.cmd backup -CopyTo E:\PlayUp-backups
```

The application stops during the backup, then restarts. The archive goes to `%LOCALAPPDATA%\PlayUp\backups`, with a copy in the `-CopyTo` folder, which should be outside this machine (USB drive, synchronised folder). To make it the default, add `PLAYUP_BACKUP_COPY=<folder>` to `docker.env` as soon as the settings file exists (right after the first `start`, before real data is entered). Old backups are not deleted.

An archive holds the whole database and the media files, and no password. It is not encrypted: it contains the names that were entered.

## Restore

```bat
.\playup.cmd restore "E:\PlayUp-backups\playup-20270101-120000-000.zip"
```

The restore **replaces** the database and the media files; nothing is merged. It first saves what it replaces in a `before-restore-….zip` archive. A backup made by a newer version of the application is refused; an older one is migrated.

This is also how to move data from another machine.

If a restore is interrupted (power cut, closed window), the other commands refuse to run until a `restore` succeeds: the database and the media files may not belong together.

### Rehearse before entering real data

1. Start a new installation, create a competition and give it a logo.
2. `backup -CopyTo <folder outside the machine>`.
3. Delete the competition or create another one.
4. `restore` the copy from that folder.
5. Check that the first competition and its logo are back, and that the second change is gone.

## Update

With a release, extract the new archive and run `.\playup.cmd update` in its `docker` folder. With a clone, update it, then:

```bat
.\playup.cmd update -Build
```

`update` gets the new image, backs up, migrates the database and starts the application. To go back, use the previous version (its archive, or a checkout with `-Build`) and `restore` the backup made before the **first** attempt of the update (the failure message names it). There is no down migration.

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
