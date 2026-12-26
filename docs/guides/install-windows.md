# Install on Windows without Docker

For a Windows machine without Docker, .NET or administrator rights. A version is a folder that holds the application, the migration bundles and PostgreSQL 18.

## Get the folder of a version

Download `playup-win-x64-X.Y.Z.zip` from the [releases](https://github.com/sandre58/MyClub/releases) and extract it.

To run an unreleased version, build the folder on a machine with the .NET SDK, Node.js, Git Bash and the Visual C++ redistributable files of Visual Studio or its Build Tools, from a clone:

```bash
npm ci
(cd src/PlayUp/web && npm run build:delivery)
dotnet tool restore
bash build/get-postgresql-windows.sh <empty folder for PostgreSQL>
bash build/package-portable.sh win-x64 <that folder> <empty folder for the version>
```

The `Windows — Portable package` CI job does the same and checks the result.

## Install

In the folder of the version, from the Command Prompt (in PowerShell, a quoted argument can break a `.cmd` launcher):

```bat
.\playup.cmd install
```

It copies the program to `%LOCALAPPDATA%\Programs\PlayUp`, creates the database with a generated password, and starts the application on <http://127.0.0.1:5290>. PostgreSQL listens on `127.0.0.1:5442`. Nothing starts with Windows: after a restart, run `start`.

PostgreSQL cannot use a path with accented characters, which some user profiles have: the script gives it the short Windows name of the folder. If the disk has no short names, the script says so; install into folders without accents with `-InstallDirectory` and `-DataDirectory`, to be repeated on each command.

`playup.cmd` runs the script even when the execution policy blocks scripts. A policy imposed on the machine can still refuse it.

## Use

In `%LOCALAPPDATA%\Programs\PlayUp`:

| Command | Effect |
| :------ | :----- |
| `.\playup.cmd start` | Starts the database and the application. It never migrates an existing database |
| `.\playup.cmd stop` | Stops the application, then the database |
| `.\playup.cmd backup -CopyTo <folder>` | Backs up the database and media files, with a copy off the machine |
| `.\playup.cmd restore <file>` | Replaces the data with that of a backup |

`backup` and `restore` behave as with Docker, and a backup made on one installation restores on the other ([backup and restore](install-docker.md#back-up), including the rehearsal to do before entering real data). To always copy backups, add `PLAYUP_BACKUP_COPY=<folder>` to the settings file.

## Update

In the folder of the **new** version:

```bat
.\playup.cmd update
```

It stops the application, backs up, replaces the program folder, migrates the database and starts. The replaced program stays in `Programs\PlayUp.previous` until the next update.

There is no down migration. To go back:

1. `stop`, then delete `%LOCALAPPDATA%\Programs\PlayUp`. The data is not there.
2. In the folder of the previous version, `install`. It ends by saying that the application is not ready, because the database is newer: that is expected here, continue.
3. `restore` the backup made before the **first** attempt of the update (the failure message names it).

## What is kept

All under `%LOCALAPPDATA%\PlayUp`, outside the program folder:

| Folder or file | Content |
| :------------- | :------ |
| `db` | PostgreSQL data |
| `media` | Media files |
| `config\playup.env` | Database password; `PLAYUP_PORT`, `PLAYUP_DB_PORT`, `PLAYUP_BACKUP_COPY` |
| `logs` | Application and database logs |
| `backups` | Backup archives |

Keep `playup.env`: the database keeps the password it was created with. The files are protected by the Windows profile only.

## Exposure

The application and PostgreSQL listen on `127.0.0.1` only. Other people signed in on the same machine can reach them; the database asks for the password, the application does not ([host exposure](host-exposure.md)).
