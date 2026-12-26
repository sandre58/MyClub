# Backup and restore of a Play'Up installation, whatever runs it. The caller gives a
# "stack": a hashtable of script blocks that act on its database server, media files and
# application. Must run on Windows PowerShell 5.1.
#
# A backup is a zip archive:
#   database.dump   pg_dump custom format, the whole database
#   media\          the media files
#   manifest.json   version, applied migrations, date and SHA-256 of every file
# It holds no secret.

Set-StrictMode -Version 2
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$formatVersion = 1
# Names given by the Media module; anything else in the folder is not a media file.
$mediaFileName = '^[0-9a-f]{32}\.(png|jpg|webp)$'

<#
.SYNOPSIS
    Starts the database server.
#>
function Start-PlayUpDatabase {
    param($Stack)

    & $Stack.StartServer | Out-Host

    # A restore interrupted between the two renames leaves no "playup" database.
    $names = @(& $Stack.InvokeSql "select datname from pg_database where datname in ('playup', 'playup_previous');" 'postgres')
    if ($names -notcontains 'playup' -and $names -contains 'playup_previous') {
        & $Stack.InvokeSql 'alter database playup_previous rename to playup;' 'postgres' | Out-Null
    }
}

function Remove-Database($stack, [string] $name) {
    & $stack.InvokeSql "drop database if exists $name with (force);" 'postgres' | Out-Host
}

# Puts the restored database in place of the current one, which is kept until the end.
function Switch-Database($stack) {
    Remove-Database $stack 'playup_previous'
    & $stack.InvokeSql "select pg_terminate_backend(pid) from pg_stat_activity where datname in ('playup', 'playup_restore') and pid <> pg_backend_pid();" 'postgres' | Out-Host
    & $stack.InvokeSql 'alter database playup rename to playup_previous;' 'postgres' | Out-Host
    try {
        & $stack.InvokeSql 'alter database playup_restore rename to playup;' 'postgres' | Out-Host
    }
    catch {
        & $stack.InvokeSql 'alter database playup_previous rename to playup;' 'postgres' | Out-Host
        throw
    }
}

<#
.SYNOPSIS
    A new database password, as hexadecimal characters.
#>
function New-PlayUpPassword {
    $bytes = New-Object byte[] 24
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $generator.GetBytes($bytes)
    $generator.Dispose()
    return -join ($bytes | ForEach-Object { $_.ToString('x2') })
}

<#
.SYNOPSIS
    Waits up to about a minute for the URL to answer with success.
#>
function Test-PlayUpReady {
    param([string] $Url)

    foreach ($attempt in 1..60) {
        try {
            Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 5 | Out-Null
            return $true
        }
        catch {
            Start-Sleep -Seconds 1
        }
    }

    return $false
}

<#
.SYNOPSIS
    The value of a "name=value" line of a settings file, or an empty text.
#>
function Get-PlayUpSetting {
    param([string] $File, [string] $Name)

    # Read as UTF-8: a folder can hold accented characters.
    $line = @(Get-Content -LiteralPath $File -Encoding UTF8) -match "^$Name=" | Select-Object -Last 1
    if ($line) { return $line.Split('=', 2)[1].Trim().Trim('"', "'") }
    return ''
}

function Get-FileSha256([string] $path) {
    return (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function New-StagingFolder([string] $dataDirectory) {
    $path = Join-Path (Join-Path $dataDirectory 'tmp') ([Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path (Join-Path $path 'media') | Out-Null
    return $path
}

# Migration identifiers recorded in the database; empty for a database without tables.
function Get-AppliedMigration($stack, [string] $historyTable) {
    $exists = @(& $stack.InvokeSql "select to_regclass('$historyTable') is not null;" 'playup')
    if ("$exists".Trim() -ne 't') {
        return @()
    }

    return @(& $stack.InvokeSql "select ""MigrationId"" from $historyTable order by 1;" 'playup') | Where-Object { $_ }
}

function Get-DatabaseMigration($stack) {
    return @{
        playup = @(Get-AppliedMigration $stack 'public."__EFMigrationsHistory"')
        media  = @(Get-AppliedMigration $stack 'media.__ef_migrations_history')
    }
}

# Present while the database and the media files may not belong together.
# Each way of running has its own, as both can use the same folder.
function Get-RestoreMarker([string] $dataDirectory, [string] $name) {
    return Join-Path $dataDirectory "restore-in-progress$name.txt"
}

<#
.SYNOPSIS
    Refuses to go on after an interrupted restore: the media purge would delete files that the database
    does not list.
#>
function Assert-NoInterruptedRestore {
    param([string] $DataDirectory, [string] $Name)

    $marker = Get-RestoreMarker $DataDirectory $Name
    if (Test-Path -LiteralPath $marker) {
        throw "A restore did not finish. Run 'restore' again, with the backup to get back. $(Get-Content -LiteralPath $marker -Raw)"
    }
}

function Get-PathComparison {
    if ($env:OS -eq 'Windows_NT' -or [Environment]::OSVersion.Platform -eq 'Win32NT') {
        return 'OrdinalIgnoreCase'
    }

    return 'Ordinal'
}

function Test-NestedOrEqualDirectory([string] $first, [string] $second) {
    $comparison = Get-PathComparison
    $first = $first.TrimEnd('\', '/')
    $second = $second.TrimEnd('\', '/')
    if ($first.Equals($second, $comparison)) { return $true }

    foreach ($parent in $first, $second) {
        $child = if ($parent -ceq $first) { $second } else { $first }
        $prefix = $parent + [System.IO.Path]::DirectorySeparatorChar
        if ($child.StartsWith($prefix, $comparison)) { return $true }
    }

    return $false
}

<#
.SYNOPSIS
    Refuses identical or nested program and data folders.
#>
function Assert-InstallDataDirectories {
    param([string] $InstallDirectory, [string] $DataDirectory)

    if (Test-NestedOrEqualDirectory $InstallDirectory $DataDirectory) {
        throw ("The program folder and the data folder must be separate and must not contain each other. " +
            "Got -InstallDirectory '$InstallDirectory' and -DataDirectory '$DataDirectory'.")
    }
}

<#
.SYNOPSIS
    Refuses when the database has migrations the release does not know.
#>
function Assert-DatabaseSupportedByRelease($stack, $release) {
    $unknown = @()
    foreach ($context in 'playup', 'media') {
        $applied = @(Get-AppliedMigration $stack $(
            if ($context -eq 'playup') { 'public."__EFMigrationsHistory"' } else { 'media.__ef_migrations_history' }))
        $unknown += $applied | Where-Object { @($release.migrations.$context) -notcontains $_ }
    }

    if ($unknown.Count -gt 0) {
        throw ("The installed database is newer than version $($release.version): unknown migrations $($unknown -join ', '). " +
            'Install that version or restore a backup from it.')
    }
}

function Test-DatabaseHasData($stack) {
    $migrations = Get-DatabaseMigration $stack
    return ($migrations.playup.Count + $migrations.media.Count) -gt 0
}

# Writes the archive from the current database and media files. The application must be stopped.
function Write-Archive($stack, [string] $dataDirectory, [string] $destination, [string] $version) {
    $stage = New-StagingFolder $dataDirectory
    try {
        $dump = Join-Path $stage 'database.dump'
        & $stack.DumpDatabase $dump | Out-Host
        & $stack.TestDump $dump | Out-Host

        $raw = Join-Path $stage 'raw'
        New-Item -ItemType Directory -Path $raw | Out-Null
        & $stack.ExportMedia $raw | Out-Host
        Get-ChildItem -LiteralPath $raw -File | Where-Object { $_.Name -cmatch $mediaFileName } |
            Move-Item -Destination (Join-Path $stage 'media')
        Remove-Item -LiteralPath $raw -Recurse -Force

        $files = @(@{ path = 'database.dump'; sha256 = Get-FileSha256 $dump })
        foreach ($file in Get-ChildItem -LiteralPath (Join-Path $stage 'media') -File) {
            $files += @{ path = "media/$($file.Name)"; sha256 = Get-FileSha256 $file.FullName }
        }

        $migrations = Get-DatabaseMigration $stack
        $manifest = @{
            formatVersion  = $formatVersion
            appVersion     = $version
            createdUtc     = [DateTime]::UtcNow.ToString('o')
            lastMigrations = @{
                playup = [string]($migrations.playup | Select-Object -Last 1)
                media  = [string]($migrations.media | Select-Object -Last 1)
            }
            migrations     = $migrations
            files          = $files
        }
        Set-Content -LiteralPath (Join-Path $stage 'manifest.json') -Encoding Ascii -Value (ConvertTo-Json $manifest -Depth 5)

        # Renamed once complete, so an interrupted backup never looks like a usable one.
        # Entry names use "/": the .NET Framework would otherwise write "\", which other systems do not read.
        $partial = "$destination.partial"
        $zip = [System.IO.Compression.ZipFile]::Open($partial, [System.IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($name in @('manifest.json') + @($files | ForEach-Object { $_.path })) {
                [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $stage $name), $name) | Out-Null
            }
        }
        finally {
            $zip.Dispose()
        }

        Move-Item -LiteralPath $partial -Destination $destination
    }
    finally {
        Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
    }
}

function New-ArchivePath([string] $dataDirectory, [string] $prefix) {
    $folder = Join-Path $dataDirectory 'backups'
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    return Join-Path $folder ('{0}-{1}.zip' -f $prefix, [DateTime]::Now.ToString('yyyyMMdd-HHmmss-fff'))
}

<#
.SYNOPSIS
    Stops the application, backs up the database and media files, and restarts it.
.PARAMETER CopyTo
    Folder outside this machine (USB drive, synchronised folder) that receives a copy.
.PARAMETER KeepStopped
    Leaves the application stopped after a successful backup, for an update.
.OUTPUTS
    The path of the backup.
#>
function Backup-PlayUp {
    param($Stack, [string] $DataDirectory, [string] $CopyTo, [switch] $KeepStopped)

    Assert-NoInterruptedRestore $DataDirectory $Stack.Name
    Start-PlayUpDatabase $Stack
    if (-not (Test-DatabaseHasData $Stack)) {
        throw 'There is nothing to back up: the database is empty.'
    }

    $version = [string](& $Stack.GetInstalledVersion)
    $wasRunning = [bool](& $Stack.IsAppRunning)
    $destination = New-ArchivePath $DataDirectory 'playup'
    $done = $false
    & $Stack.StopApp | Out-Host
    try {
        Write-Archive $Stack $DataDirectory $destination $version
        Write-Host "Backup written: $destination"

        # Copied before the restart, which can fail.
        if ($CopyTo) {
            $copy = Join-Path $CopyTo (Split-Path -Leaf $destination)
            Copy-Item -LiteralPath $destination -Destination $copy
            if ((Get-FileSha256 $copy) -ne (Get-FileSha256 $destination)) {
                throw "The copy '$copy' differs from the backup."
            }

            Write-Host "Copy written: $copy"
        }
        else {
            Write-Warning 'No copy off this machine: use -CopyTo, or set PLAYUP_BACKUP_COPY in the settings file.'
        }

        $done = $true
    }
    finally {
        # A failed backup never leaves the application stopped.
        if ($wasRunning -and -not ($done -and $KeepStopped)) {
            & $Stack.ResumeApp | Out-Host
        }
    }

    return $destination
}

# Extracts an archive and checks that it is complete and undamaged.
function Expand-Archived([string] $archive, [string] $stage) {
    [System.IO.Compression.ZipFile]::ExtractToDirectory($archive, $stage)
    $manifestPath = Join-Path $stage 'manifest.json'
    if (-not (Test-Path -LiteralPath $manifestPath)) {
        throw "'$archive' is not a Play'Up backup."
    }

    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($manifest.formatVersion -ne $formatVersion) {
        throw "Unsupported backup format '$($manifest.formatVersion)'."
    }

    foreach ($file in @($manifest.files)) {
        $path = Join-Path $stage $file.path
        if (-not (Test-Path -LiteralPath $path) -or (Get-FileSha256 $path) -ne $file.sha256) {
            throw "The backup is damaged: '$($file.path)' is missing or altered."
        }
    }

    return $manifest
}

<#
.SYNOPSIS
    Replaces the database and media files with those of a backup, then migrates and starts.
.DESCRIPTION
    Refuses a backup that holds a migration the installed application does not know.
    What it replaces is backed up first.
#>
function Restore-PlayUp {
    param($Stack, [string] $DataDirectory, [string] $Archive)

    $stage = New-StagingFolder $DataDirectory
    try {
        $manifest = Expand-Archived $Archive $stage

        $release = & $Stack.GetRelease
        $unknown = @()
        foreach ($context in 'playup', 'media') {
            $unknown += @($manifest.migrations.$context) | Where-Object { @($release.migrations.$context) -notcontains $_ }
        }

        if ($unknown.Count -gt 0) {
            throw "This backup (version $($manifest.appVersion)) is newer than the application: unknown migrations $($unknown -join ', '). Install that version first."
        }

        Start-PlayUpDatabase $Stack
        $wasRunning = [bool](& $Stack.IsAppRunning)
        & $Stack.StopApp | Out-Host

        $safety = $null
        if (Test-DatabaseHasData $Stack) {
            $safety = New-ArchivePath $DataDirectory 'before-restore'
            Write-Archive $Stack $DataDirectory $safety ([string](& $Stack.GetInstalledVersion))
            Write-Host "What the restore replaces is saved in: $safety"
        }

        # Everything that can fail on the content of the backup happens beside the data in use.
        try {
            Remove-Database $Stack 'playup_restore'
            & $Stack.InvokeSql 'create database playup_restore;' 'postgres' | Out-Host
            & $Stack.LoadDatabase (Join-Path $stage 'database.dump') 'playup_restore' | Out-Host
            & $Stack.StageMedia (Join-Path $stage 'media') | Out-Host
        }
        catch {
            Write-Warning 'The restore failed before replacing anything: the data is unchanged.'
            if ($wasRunning) {
                & $Stack.ResumeApp | Out-Host
            }

            throw
        }

        $previousMedia = '.previous-' + [DateTime]::Now.ToString('yyyyMMddHHmmss')
        $marker = Get-RestoreMarker $DataDirectory $Stack.Name
        $hint = if ($safety) { "What it was replacing is saved in: $safety" } else { '' }
        # A marker left by an earlier attempt names the data that matters.
        if (Test-Path -LiteralPath $marker) {
            $hint = "$(Get-Content -LiteralPath $marker -Raw)".Trim()
        }
        else {
            Set-Content -LiteralPath $marker -Encoding UTF8 -Value $hint
        }

        try {
            Switch-Database $Stack
            & $Stack.SwapMedia $previousMedia | Out-Host
            Remove-Item -LiteralPath $marker
            & $Stack.Migrate | Out-Host
            & $Stack.StartApp | Out-Host
        }
        catch {
            Write-Warning "The restore did not finish. $hint"
            throw
        }

        # Without a safety backup, the replaced media files are the only copy: they are kept.
        Remove-Database $Stack 'playup_previous'
        if ($safety) {
            & $Stack.DiscardMedia $previousMedia | Out-Host
        }
        if (-not $safety) {
            Write-Host "Media files that were there before are kept in the media folder, under '$previousMedia'."
        }

        Write-Host "Restored: $Archive"
    }
    finally {
        Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Export-ModuleMember -Function Backup-PlayUp, Restore-PlayUp, Assert-NoInterruptedRestore, Assert-InstallDataDirectories,
    Assert-DatabaseSupportedByRelease, Start-PlayUpDatabase, New-PlayUpPassword, Test-PlayUpReady, Get-PlayUpSetting,
    Test-NestedOrEqualDirectory
