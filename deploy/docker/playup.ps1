<#
.SYNOPSIS
    Runs, backs up and updates the Play'Up production stack (Docker).
.DESCRIPTION
    start    Creates the settings file on first use, prepares a new database, starts the application and
             waits until it is ready. An existing database is never migrated.
    stop     Stops the containers. Data stays in the Docker volumes.
    backup   Stops the application, backs up the database and media files, and restarts it.
    restore  Replaces the database and media files with those of a backup: restore <file>.
    update   Backs up, migrates the database and starts the new version.
.PARAMETER Path
    The backup to restore.
.PARAMETER CopyTo
    Folder outside this machine that receives a copy of each backup. Default: PLAYUP_BACKUP_COPY in the
    settings file.
.PARAMETER Build
    Builds the image from this clone of the repository first.
.PARAMETER DataDirectory
    Folder of the settings file, outside the installation. Default: PlayUp in the local application data.
#>
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('start', 'stop', 'backup', 'restore', 'update')]
    [string] $Command,
    [Parameter(Position = 1)]
    [string] $Path,
    [string] $CopyTo,
    [switch] $Build,
    [string] $DataDirectory = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'PlayUp')
)

# Must run on Windows PowerShell 5.1.
Set-StrictMode -Version 2
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path (Split-Path $PSScriptRoot -Parent) 'common/PlayUpBackup.psm1') -Force

# .NET does not follow the location of PowerShell: paths are made full once.
function Resolve-FullPath([string] $value) {
    return $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($value)
}

$DataDirectory = Resolve-FullPath $DataDirectory
$settingsFile = Join-Path $DataDirectory 'docker.env'
$composeFiles = @('--file', (Join-Path $PSScriptRoot 'compose.yml'))
if ($Build) {
    $composeFiles += @('--file', (Join-Path $PSScriptRoot 'compose.build.yml'))
}

# PowerShell does not stop on a failed native command: every call is checked.
function Invoke-Compose {
    & docker compose --env-file $settingsFile @composeFiles @args
    if ($LASTEXITCODE -ne 0) {
        throw "docker compose $args failed with exit code $LASTEXITCODE."
    }
}

function New-Settings {
    $volumes = @(& docker volume ls --format '{{.Name}}')
    if ($LASTEXITCODE -ne 0) {
        throw 'Docker does not answer. Start Docker and try again.'
    }

    # A new password would not match the one the existing database was created with.
    if ($volumes -contains 'playup-prod-db') {
        throw "The database volume exists but '$settingsFile' is missing. Restore that file."
    }

    $bytes = New-Object byte[] 24
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $generator.GetBytes($bytes)
    $generator.Dispose()
    $password = -join ($bytes | ForEach-Object { $_.ToString('x2') })

    New-Item -ItemType Directory -Force -Path $DataDirectory | Out-Null
    Set-Content -Path $settingsFile -Encoding Ascii -Value "PLAYUP_DB_PASSWORD=$password"
    Write-Host "Created $settingsFile. Keep it: it holds the database password."
}

function Get-Setting([string] $name) {
    $line = @(Get-Content $settingsFile) -match "^$name=" | Select-Object -Last 1
    if ($line) { return $line.Split('=', 2)[1].Trim().Trim('"', "'") }
    return ''
}

function Get-PublishedPort {
    if ($env:PLAYUP_PORT) { return $env:PLAYUP_PORT }
    $port = Get-Setting 'PLAYUP_PORT'
    if ($port) { return $port }
    return '5290'
}

function Test-Ready([string] $url) {
    foreach ($attempt in 1..60) {
        try {
            Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 5 | Out-Null
            return $true
        }
        catch {
            Start-Sleep -Seconds 1
        }
    }

    return $false
}

function Start-App {
    Invoke-Compose up --detach app
    $address = "http://127.0.0.1:$(Get-PublishedPort)"
    if (-not (Test-Ready "$address/health/ready")) {
        Invoke-Compose logs --tail 20 app
        Invoke-Compose stop app
        throw "Play'Up is not ready, see the log above. 'start' never migrates an existing database: run 'update', which backs it up first."
    }

    Write-Host "Play'Up is ready: $address"
}

# The existing container, whatever image has been built since.
function Resume-App {
    Invoke-Compose start app
    if (-not (Test-Ready "http://127.0.0.1:$(Get-PublishedPort)/health/ready")) {
        Write-Warning "Play'Up restarted but is not ready: see 'docker logs playup-prod-app-1'."
    }
}

# The SQL goes through standard input: quoting it as an argument differs between PowerShell versions.
function Invoke-Sql([string] $sql, [string] $database = 'playup') {
    # Without a byte order mark, which psql would read as part of the statement.
    $OutputEncoding = New-Object System.Text.UTF8Encoding($false)
    $sql | & docker compose --env-file $settingsFile @composeFiles exec -T postgres psql -U playup -d $database -tA -v ON_ERROR_STOP=1
    if ($LASTEXITCODE -ne 0) {
        throw "The SQL command failed on '$database'."
    }
}

function Read-Release([string[]] $lines) {
    return ($lines -join "`n") | ConvertFrom-Json
}

function Invoke-InMedia([string] $script) {
    Invoke-Compose run --rm --no-deps -T --user root --entrypoint sh app -c "set -e; $script"
}

# What the backup module needs to know about this stack.
$stack = @{
    StartDatabase       = {
        Invoke-Compose up --detach --wait postgres

        # A restore interrupted between the two renames leaves no "playup" database.
        $names = @(Invoke-Sql "select datname from pg_database where datname in ('playup', 'playup_previous');" 'postgres')
        if ($names -notcontains 'playup' -and $names -contains 'playup_previous') {
            Invoke-Sql 'alter database playup_previous rename to playup;' 'postgres' | Out-Null
        }
    }
    InvokeSql           = { param($sql) Invoke-Sql $sql }
    IsAppRunning        = { [bool](Invoke-Compose ps --status running --quiet app) }
    StopApp             = { Invoke-Compose stop app }
    StartApp            = { Start-App }
    ResumeApp           = { Resume-App }
    Migrate             = { Invoke-Compose run --rm migrate }

    # The version that last ran: the existing container, even when a newer image is already built.
    GetInstalledVersion = {
        if (-not (Invoke-Compose ps --all --quiet app)) {
            Invoke-Compose up --no-start app | Out-Host
        }

        $file = Join-Path $DataDirectory 'installed-release.json'
        try {
            Invoke-Compose cp app:/app/release.json $file | Out-Host
            return (Read-Release (Get-Content -LiteralPath $file)).version
        }
        catch {
            return 'unknown'
        }
        finally {
            Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue
        }
    }

    # The image that will run.
    GetImageRelease     = {
        Read-Release (Invoke-Compose run --rm --no-deps -T --entrypoint cat app /app/release.json)
    }

    DumpDatabase        = {
        param($file)
        Invoke-Compose exec -T postgres pg_dump -U playup -d playup -Fc -f /tmp/playup.dump
        Invoke-Compose cp postgres:/tmp/playup.dump $file
        Invoke-Compose exec -T postgres rm /tmp/playup.dump
    }

    TestDump            = {
        param($file)
        Invoke-Compose cp $file postgres:/tmp/check.dump
        Invoke-Compose exec -T postgres pg_restore --list /tmp/check.dump | Out-Null
    }

    LoadDatabase        = {
        param($file)
        Invoke-Compose cp $file postgres:/tmp/restore.dump
        Invoke-Sql 'drop database if exists playup_restore with (force);' 'postgres'
        Invoke-Sql 'create database playup_restore;' 'postgres'
        Invoke-Compose exec -T postgres pg_restore -U playup -d playup_restore --no-owner --no-acl --exit-on-error /tmp/restore.dump
    }

    SwapDatabase        = {
        Invoke-Sql 'drop database if exists playup_previous with (force);' 'postgres'
        Invoke-Sql "select pg_terminate_backend(pid) from pg_stat_activity where datname in ('playup', 'playup_restore') and pid <> pg_backend_pid();" 'postgres'
        Invoke-Sql 'alter database playup rename to playup_previous;' 'postgres'
        try {
            Invoke-Sql 'alter database playup_restore rename to playup;' 'postgres'
        }
        catch {
            Invoke-Sql 'alter database playup_previous rename to playup;' 'postgres'
            throw
        }
    }

    ExportMedia         = { param($directory) Invoke-Compose cp app:/data/media/. $directory }

    # The purge and the application only see the files at the root of the folder, not in these subfolders.
    StageMedia          = {
        param($directory)
        # A new installation has no container to copy into yet.
        Invoke-Compose up --no-start app
        Invoke-InMedia 'rm -rf /data/media/.incoming'
        Invoke-Compose cp "$directory/." app:/data/media/.incoming
        Invoke-InMedia 'chown -R $APP_UID /data/media/.incoming'
    }

    SwapMedia           = {
        param($previous)
        Invoke-InMedia ("cd /data/media; mkdir $previous; " +
            "find . -maxdepth 1 -type f -exec mv -t $previous {} +; " +
            'find .incoming -maxdepth 1 -type f -exec mv -t . {} +; rm -rf .incoming; ' +
            "chown `$APP_UID . $previous")
    }

    DiscardPrevious     = {
        param($previous)
        Invoke-Sql 'drop database if exists playup_previous with (force);' 'postgres'
        if ($previous) {
            Invoke-InMedia "rm -rf /data/media/$previous"
        }
    }
}

if (-not (Test-Path $settingsFile)) {
    if ($Command -in 'stop', 'backup', 'update') {
        Write-Host 'Nothing to do: Play''Up was never started.'
        exit 0
    }

    New-Settings
}

if ($Command -eq 'stop') {
    Invoke-Compose stop
    exit 0
}

if ($Command -ne 'restore') {
    Assert-NoInterruptedRestore $DataDirectory
}

# Names the backup made before the first attempt of an update that has not succeeded yet.
$updateMarker = Join-Path $DataDirectory 'update-backup.txt'

if ($Command -eq 'restore') {
    if (-not $Path) { throw 'Give the backup to restore: restore <file>.' }
    $Path = Resolve-FullPath $Path
    if (-not (Test-Path -LiteralPath $Path)) { throw "No backup at '$Path'." }
}

if ($Build) {
    Invoke-Compose build app
}

if (-not $CopyTo) { $CopyTo = Get-Setting 'PLAYUP_BACKUP_COPY' }
# Only for the commands that copy: an unplugged drive must not stop 'start' or 'restore'.
if ($CopyTo -and $Command -in 'backup', 'update') {
    $CopyTo = Resolve-FullPath $CopyTo
    # Checked before anything stops.
    if (-not (Test-Path -LiteralPath $CopyTo -PathType Container)) { throw "No folder for the copy at '$CopyTo'." }
}

switch ($Command) {
    'backup' {
        Backup-PlayUp -Stack $stack -DataDirectory $DataDirectory -CopyTo $CopyTo | Out-Null
    }
    'restore' {
        Restore-PlayUp -Stack $stack -DataDirectory $DataDirectory -Archive $Path
        Remove-Item -LiteralPath $updateMarker -ErrorAction SilentlyContinue
    }
    'update' {
        $backup = Backup-PlayUp -Stack $stack -DataDirectory $DataDirectory -CopyTo $CopyTo -KeepStopped
        if (Test-Path -LiteralPath $updateMarker) {
            # A half-migrated database was just backed up: the earlier backup is the one to go back to.
            $backup = (Get-Content -LiteralPath $updateMarker -Raw).Trim()
        }
        else {
            Set-Content -LiteralPath $updateMarker -Encoding Ascii -Value $backup
        }

        try {
            Invoke-Compose run --rm migrate
            Start-App
            Remove-Item -LiteralPath $updateMarker
        }
        catch {
            Write-Warning "The update failed. To go back: install the previous version, then restore '$backup'."
            throw
        }
    }
    'start' {
        & $stack.StartDatabase

        # The Media history table is the last thing a first migration creates.
        $isNew = Invoke-Sql "select to_regclass('media.__ef_migrations_history') is null;"
        if ("$isNew".Trim() -eq 't') {
            Invoke-Compose run --rm migrate
        }

        Start-App
    }
}
