<#
.SYNOPSIS
    Installs and runs Play'Up without Docker or administrator rights.
.DESCRIPTION
    install  Copies this folder to the installation folder, creates the database and starts the application.
    start    Starts the database and the application. An existing database is never migrated.
    stop     Stops the application, then the database.
    backup   Stops the application, backs up the database and media files, and restarts it.
    restore  Replaces the database and media files with those of a backup: restore <file>.
    update   From the folder of a new version: backs up, replaces the program, migrates and starts.
.PARAMETER Path
    The backup to restore.
.PARAMETER CopyTo
    Folder outside this machine that receives a copy of each backup. Default: PLAYUP_BACKUP_COPY in the
    settings file.
.PARAMETER InstallDirectory
    Program folder, replaced by an update.
.PARAMETER DataDirectory
    Database, media files, settings, logs and backups, kept by an update.
#>
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('install', 'start', 'stop', 'backup', 'restore', 'update')]
    [string] $Command,
    [Parameter(Position = 1)]
    [string] $Path,
    [string] $CopyTo,
    [string] $InstallDirectory,
    [string] $DataDirectory = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'PlayUp')
)

if (-not $InstallDirectory) { $InstallDirectory = $PSScriptRoot }

# Must run on Windows PowerShell 5.1. It also runs on Linux, to be tested there.
Set-StrictMode -Version 2
$ErrorActionPreference = 'Stop'

$module = Join-Path $PSScriptRoot 'common/PlayUpBackup.psm1'
if (-not (Test-Path -LiteralPath $module)) {
    $module = Join-Path $PSScriptRoot '../common/PlayUpBackup.psm1'
}

Import-Module $module -Force

$onWindows = [Environment]::OSVersion.Platform -eq 'Win32NT'
$suffix = if ($onWindows) { '.exe' } else { '' }

# .NET does not follow the location of PowerShell: paths are made full once.
function Resolve-FullPath([string] $value) {
    return [System.IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($value))
}

$InstallDirectory = Resolve-FullPath $InstallDirectory
$DataDirectory = Resolve-FullPath $DataDirectory
$source = Resolve-FullPath $PSScriptRoot
Assert-InstallDataDirectories $InstallDirectory $DataDirectory

$application = Join-Path $InstallDirectory 'app'
$binaries = Join-Path $InstallDirectory 'pgsql/bin'
$hostExecutable = Join-Path $application "MyClub.PlayUp.Host$suffix"
$cluster = Join-Path $DataDirectory 'db'
$media = Join-Path $DataDirectory 'media'
$logs = Join-Path $DataDirectory 'logs'
$settingsFile = Join-Path $DataDirectory 'config/playup.env'
# Names the backup made before the first attempt of an update that has not succeeded yet.
$updateMarker = Join-Path $DataDirectory 'update-backup-portable.txt'

function Get-Setting([string] $name, [string] $default) {
    $value = if (Test-Path -LiteralPath $settingsFile) { Get-PlayUpSetting $settingsFile $name } else { '' }
    if ($value) { return $value }
    return $default
}

function Get-Url {
    return "http://127.0.0.1:$(Get-Setting 'PLAYUP_PORT' '5290')"
}

# The PostgreSQL server of Windows fails on a path with accented characters, such as that of some user
# profiles: it is given the short (8.3) name of the folder, which has none.
function Get-ServerPath([string] $folder) {
    $plain = '^[\x20-\x7E]*$'
    if (-not $onWindows -or $folder -cmatch $plain -or -not (Test-Path -LiteralPath $folder)) { return $folder }

    $short = (New-Object -ComObject Scripting.FileSystemObject).GetFolder($folder).ShortPath
    if ($short -cnotmatch $plain) {
        throw "PostgreSQL cannot use '$folder': it has accented characters and no short name. Install with -InstallDirectory and -DataDirectory set to folders without them."
    }

    return $short
}

function Get-Binary([string] $tool) {
    return Join-Path (Get-ServerPath $binaries) "$tool$suffix"
}

function Get-Cluster {
    return Join-Path (Get-ServerPath $DataDirectory) 'db'
}

# PowerShell does not stop on a failed native command: every call is checked.
function Invoke-Tool([string] $tool) {
    & (Get-Binary $tool) @args
    if ($LASTEXITCODE -ne 0) {
        throw "$tool failed with exit code $LASTEXITCODE."
    }
}

function Get-ClientOptions {
    return @('-h', '127.0.0.1', '-p', (Get-Setting 'PLAYUP_DB_PORT' '5442'), '-U', 'playup')
}

function Invoke-Sql([string] $sql, [string] $database) {
    # Without a byte order mark, which psql would read as part of the statement.
    $OutputEncoding = New-Object System.Text.UTF8Encoding($false)
    $options = Get-ClientOptions
    $sql | & (Get-Binary psql) @options -d $database -X -q -tA -v ON_ERROR_STOP=1
    if ($LASTEXITCODE -ne 0) {
        throw "The SQL command failed on '$database'."
    }
}

function Test-DatabaseServer {
    if (-not (Test-Path -LiteralPath (Join-Path $cluster 'PG_VERSION'))) { return $false }
    & (Get-Binary pg_ctl) status -D (Get-Cluster) | Out-Null
    return $LASTEXITCODE -eq 0
}

function Start-DatabaseServer {
    if (Test-DatabaseServer) { return }

    New-Item -ItemType Directory -Force -Path $logs | Out-Null
    $port = Get-Setting 'PLAYUP_DB_PORT' '5442'
    $log = Join-Path (Get-ServerPath $logs) 'postgres.log'
    $data = Get-Cluster
    if ($onWindows) {
        # Started without inheriting the handles of this console, which the server would otherwise hold open.
        $arguments = "start -w -D `"$data`" -l `"$log`" -o `"-p $port`""
        $process = Start-Process -FilePath (Get-Binary pg_ctl) -ArgumentList $arguments -WindowStyle Hidden -PassThru
        $null = $process.Handle
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "PostgreSQL did not start: see '$log'." }
    }
    else {
        Invoke-Tool pg_ctl start -w -D $data -l $log -o "-p $port" | Out-Host
    }
}

function Stop-DatabaseServer {
    if (Test-DatabaseServer) {
        Invoke-Tool pg_ctl stop -w -m fast -D (Get-Cluster) | Out-Host
    }
}

# Found by their executable, so that a stale process identifier never stops another program.
function Get-HostProcess {
    return @(Get-Process -Name 'MyClub.PlayUp.Host' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $hostExecutable })
}

function Stop-Application {
    foreach ($process in Get-HostProcess) {
        Stop-Process -Id $process.Id -Force
        $process.WaitForExit()
    }
}

function Set-ApplicationEnvironment {
    $password = Get-Setting 'PLAYUP_DB_PASSWORD' ''
    $connection = "Host=127.0.0.1;Port=$(Get-Setting 'PLAYUP_DB_PORT' '5442');Database=playup;Username=playup;Password=$password"
    $env:ConnectionStrings__PlayUp = $connection
    $env:ConnectionStrings__Media = $connection
    $env:Media__StorageRoot = $media
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
}

function Test-PortInUse([int] $port) {
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $client.Connect('127.0.0.1', $port)
        return $true
    }
    catch {
        return $false
    }
    finally {
        $client.Close()
    }
}

function Start-HostProcess {
    if (@(Get-HostProcess).Count -gt 0) { return }

    # Another application on this port would answer the readiness probe in place of this one.
    $port = Get-Setting 'PLAYUP_PORT' '5290'
    if (Test-PortInUse $port) {
        throw "Port $port is already used by another application. Stop it, or set PLAYUP_PORT in '$settingsFile'."
    }

    New-Item -ItemType Directory -Force -Path $logs | Out-Null
    $log = Join-Path $logs 'host.log'
    if (Test-Path -LiteralPath $log) {
        Move-Item -LiteralPath $log -Destination (Join-Path $logs 'host.previous.log') -Force
    }

    Set-ApplicationEnvironment
    # A shell redirects the console log to a file.
    if ($onWindows) {
        $arguments = "/d /s /c `"`"$hostExecutable`" --urls $(Get-Url) > `"$log`" 2>&1`""
        Start-Process -FilePath $env:ComSpec -ArgumentList $arguments -WorkingDirectory $application -WindowStyle Hidden
    }
    else {
        Start-Process -FilePath '/bin/sh' -ArgumentList "-c `"exec '$hostExecutable' --urls $(Get-Url) > '$log' 2>&1`"" -WorkingDirectory $application
    }
}

function Test-ApplicationReady {
    return (Test-PlayUpReady "$(Get-Url)/health/ready") -and @(Get-HostProcess).Count -gt 0
}

function Start-Application {
    Start-HostProcess
    if (-not (Test-ApplicationReady)) {
        $log = Join-Path $logs 'host.log'
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 20 | Out-Host }
        Stop-Application
        throw "Play'Up is not ready, see the log above. 'start' never migrates an existing database: run 'update' from the folder of the version, which backs it up first."
    }

    Write-Host "Play'Up is ready: $(Get-Url)"
}

function Resume-Application {
    Start-HostProcess
    if (-not (Test-ApplicationReady)) {
        Write-Warning "Play'Up restarted but is not ready: see '$(Join-Path $logs 'host.log')'."
    }
}

function Invoke-Migration {
    Set-ApplicationEnvironment
    Push-Location -LiteralPath $application
    try {
        foreach ($bundle in 'efbundle-playup', 'efbundle-media') {
            & (Join-Path $application "bundles/$bundle$suffix") | Out-Host
            if ($LASTEXITCODE -ne 0) { throw "$bundle failed with exit code $LASTEXITCODE." }
        }
    }
    finally {
        Pop-Location
    }
}

function Get-InstalledRelease {
    return Get-Content -LiteralPath (Join-Path $application 'release.json') -Raw | ConvertFrom-Json
}

function Get-MediaFile([string] $folder) {
    return @(Get-ChildItem -LiteralPath $folder -File -ErrorAction SilentlyContinue)
}

# What the backup module needs to know about this stack.
$stack = @{
    Name                = '-portable'
    StartServer         = { Start-DatabaseServer }
    InvokeSql           = { param($sql, $database) Invoke-Sql $sql $database }
    IsAppRunning        = { @(Get-HostProcess).Count -gt 0 }
    StopApp             = { Stop-Application }
    StartApp            = { Start-Application }
    ResumeApp           = { Resume-Application }
    Migrate             = { Invoke-Migration }
    GetInstalledVersion = { (Get-InstalledRelease).version }
    GetRelease          = { Get-InstalledRelease }

    DumpDatabase        = {
        param($file)
        $options = Get-ClientOptions
        Invoke-Tool pg_dump @options -d playup -Fc -f $file
    }

    TestDump            = { param($file) Invoke-Tool pg_restore --list $file | Out-Null }

    LoadDatabase        = {
        param($file, $database)
        $options = Get-ClientOptions
        Invoke-Tool pg_restore @options -d $database --no-owner --no-acl --exit-on-error $file
    }

    ExportMedia         = {
        param($directory)
        Get-MediaFile $media | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $directory }
    }

    # The purge and the application only see the files at the root of the folder, not in these subfolders.
    StageMedia          = {
        param($directory)
        $incoming = Join-Path $media '.incoming'
        Remove-Item -LiteralPath $incoming -Recurse -Force -ErrorAction SilentlyContinue
        New-Item -ItemType Directory -Force -Path $incoming | Out-Null
        Get-MediaFile $directory | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $incoming }
    }

    SwapMedia           = {
        param($previous)
        $kept = Join-Path $media $previous
        $incoming = Join-Path $media '.incoming'
        New-Item -ItemType Directory -Path $kept | Out-Null
        Get-MediaFile $media | ForEach-Object { Move-Item -LiteralPath $_.FullName -Destination $kept }
        Get-MediaFile $incoming | ForEach-Object { Move-Item -LiteralPath $_.FullName -Destination $media }
        Remove-Item -LiteralPath $incoming -Recurse -Force
    }

    DiscardMedia        = { param($previous) Remove-Item -LiteralPath (Join-Path $media $previous) -Recurse -Force }
}

# The password reaches the PostgreSQL tools through the environment, never through their arguments.
function Set-ClientEnvironment {
    $env:PGPASSWORD = Get-Setting 'PLAYUP_DB_PASSWORD' ''
    $env:PGCLIENTENCODING = 'UTF8'
}

function Initialize-Data {
    foreach ($folder in $media, $logs, (Split-Path $settingsFile -Parent)) {
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
    }

    $hasCluster = Test-Path -LiteralPath (Join-Path $cluster 'PG_VERSION')
    if (-not (Test-Path -LiteralPath $settingsFile)) {
        # A new password would not match the one the existing database was created with.
        if ($hasCluster) { throw "The database exists but '$settingsFile' is missing. Restore that file." }
        Set-Content -LiteralPath $settingsFile -Encoding Ascii -Value "PLAYUP_DB_PASSWORD=$(New-PlayUpPassword)"
        Write-Host "Created $settingsFile. Keep it: it holds the database password."
    }

    if ($hasCluster) { return }

    # Created beside its place, then renamed: an interrupted creation is never taken for a database.
    $new = "$(Get-Cluster).new"
    Remove-Item -LiteralPath $new -Recurse -Force -ErrorAction SilentlyContinue
    $passwordFile = Join-Path (Split-Path $settingsFile -Parent) 'initdb.pwd'
    try {
        Set-Content -LiteralPath $passwordFile -Encoding Ascii -Value (Get-Setting 'PLAYUP_DB_PASSWORD' '')
        Invoke-Tool initdb -D $new -U playup -E UTF8 --locale=C --locale-provider=builtin --builtin-locale=C.UTF-8 -A scram-sha-256 "--pwfile=$passwordFile" | Out-Host
    }
    finally {
        Remove-Item -LiteralPath $passwordFile -ErrorAction SilentlyContinue
    }

    # This machine only. The port is given at each start.
    $configuration = "listen_addresses = '127.0.0.1'"
    if (-not $onWindows) { $configuration += "`nunix_socket_directories = ''" }
    Add-Content -LiteralPath (Join-Path $new 'postgresql.conf') -Encoding Ascii -Value $configuration
    Move-Item -LiteralPath $new -Destination $cluster
}

function Copy-Program {
    New-Item -ItemType Directory -Force -Path $InstallDirectory | Out-Null
    Get-ChildItem -LiteralPath $source | Copy-Item -Destination $InstallDirectory -Recurse
}

# A new database is prepared; an existing one is only used.
function Start-Installation {
    Initialize-Data
    Set-ClientEnvironment
    Start-PlayUpDatabase $stack
    $exists = @(Invoke-Sql "select 1 from pg_database where datname = 'playup';" 'postgres')
    # The Media history table is the last thing a first migration creates.
    if ("$exists".Trim() -ne '1' -or "$(Invoke-Sql "select to_regclass('media.__ef_migrations_history') is null;" 'playup')".Trim() -eq 't') {
        Invoke-Migration
    }

    Start-Application
    # The database matches the application: an earlier failed update is over.
    Remove-Item -LiteralPath $updateMarker -ErrorAction SilentlyContinue
}

function Assert-Installed {
    if (-not (Test-Path -LiteralPath $hostExecutable)) {
        throw "Play'Up is not installed in '$InstallDirectory'. Run 'install' from the folder of a version."
    }
}

function Assert-ArchiveFolder {
    # An update also deletes the previous program folder, which cannot be its own source.
    $installed = $InstallDirectory.TrimEnd('\', '/')
    if ($source.TrimEnd('\', '/') -in $installed, "$installed.previous" -or -not (Test-Path -LiteralPath (Join-Path $source 'app/release.json'))) {
        throw "Run '$Command' from the folder of the version to install, not from the installation."
    }
}

if ($Command -eq 'stop') {
    if (-not (Test-Path -LiteralPath $hostExecutable)) {
        Write-Host "Play'Up is not installed in '$InstallDirectory'."
        exit 0
    }

    $dbRunning = Test-DatabaseServer
    if (@(Get-HostProcess).Count -eq 0 -and -not $dbRunning) {
        Write-Host "Play'Up is not running."
        exit 0
    }

    Stop-Application
    Stop-DatabaseServer
    exit 0
}

if ($Command -eq 'restore') {
    if (-not $Path) { throw 'Give the backup to restore: restore <file>.' }
    $Path = Resolve-FullPath $Path
    if (-not (Test-Path -LiteralPath $Path)) { throw "No backup at '$Path'." }
}
else {
    Assert-NoInterruptedRestore $DataDirectory '-portable'
}

if (-not $CopyTo) { $CopyTo = Get-Setting 'PLAYUP_BACKUP_COPY' '' }
# Only for the commands that copy: an unplugged drive must not stop 'start' or 'restore'.
if ($CopyTo -and $Command -in 'backup', 'update') {
    $CopyTo = Resolve-FullPath $CopyTo
    # Checked before anything stops.
    if (-not (Test-Path -LiteralPath $CopyTo -PathType Container)) { throw "No folder for the copy at '$CopyTo'." }
}

switch ($Command) {
    'install' {
        Assert-ArchiveFolder
        if (Test-Path -LiteralPath $InstallDirectory) {
            throw "'$InstallDirectory' exists: run 'update' to install another version."
        }

        Copy-Program
        Start-Installation
        Write-Host "Installed. From now on, use: $(Join-Path $InstallDirectory 'playup.cmd')"
    }
    'start' {
        Assert-Installed
        Start-Installation
    }
    'backup' {
        Assert-Installed
        Set-ClientEnvironment
        Backup-PlayUp -Stack $stack -DataDirectory $DataDirectory -CopyTo $CopyTo | Out-Null
    }
    'restore' {
        Assert-Installed
        Set-ClientEnvironment
        Restore-PlayUp -Stack $stack -DataDirectory $DataDirectory -Archive $Path
        Remove-Item -LiteralPath $updateMarker -ErrorAction SilentlyContinue
    }
    'update' {
        Assert-ArchiveFolder
        Assert-Installed
        Set-ClientEnvironment
        $targetRelease = Get-Content -LiteralPath (Join-Path $source 'app/release.json') -Raw | ConvertFrom-Json
        Start-PlayUpDatabase $stack
        Assert-DatabaseSupportedByRelease $stack $targetRelease
        $backup = Backup-PlayUp -Stack $stack -DataDirectory $DataDirectory -CopyTo $CopyTo -KeepStopped
        # The files of a running server cannot be replaced.
        Stop-DatabaseServer
        $previous = "$InstallDirectory.previous"
        Remove-Item -LiteralPath $previous -Recurse -Force -ErrorAction SilentlyContinue
        Move-Item -LiteralPath $InstallDirectory -Destination $previous
        try {
            Copy-Program
        }
        catch {
            Remove-Item -LiteralPath $InstallDirectory -Recurse -Force -ErrorAction SilentlyContinue
            Move-Item -LiteralPath $previous -Destination $InstallDirectory
            Start-DatabaseServer
            Resume-Application
            throw
        }

        # Written just before the database changes, so that a marker never outlives an untouched one.
        if (Test-Path -LiteralPath $updateMarker) {
            # A half-migrated database was just backed up: the earlier backup is the one to go back to.
            $backup = (Get-Content -LiteralPath $updateMarker -Raw).Trim()
        }
        else {
            Set-Content -LiteralPath $updateMarker -Encoding UTF8 -Value $backup
        }

        try {
            Start-DatabaseServer
            Invoke-Migration
            Start-Application
            Remove-Item -LiteralPath $updateMarker
        }
        catch {
            Write-Warning "The update failed. To go back: run 'stop', delete '$InstallDirectory', run 'install' from the previous version, then 'restore' '$backup'."
            throw
        }
    }
}
