# Backup and restore of a Play'Up installation, whatever runs it. The caller gives a
# "stack": a hashtable of script blocks that act on its database, media files and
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
    $exists = @(& $stack.InvokeSql "select to_regclass('$historyTable') is not null;")
    if ("$exists".Trim() -ne 't') {
        return @()
    }

    return @(& $stack.InvokeSql "select ""MigrationId"" from $historyTable order by 1;") | Where-Object { $_ }
}

function Get-DatabaseMigration($stack) {
    return @{
        playup = @(Get-AppliedMigration $stack 'public."__EFMigrationsHistory"')
        media  = @(Get-AppliedMigration $stack 'media.__ef_migrations_history')
    }
}

# Present while the database and the media files may not belong together.
function Get-RestoreMarker([string] $dataDirectory) {
    return Join-Path $dataDirectory 'restore-in-progress.txt'
}

<#
.SYNOPSIS
    Refuses to go on after an interrupted restore: the media purge would delete files that the database
    does not list.
#>
function Assert-NoInterruptedRestore {
    param([string] $DataDirectory)

    $marker = Get-RestoreMarker $DataDirectory
    if (Test-Path -LiteralPath $marker) {
        throw "A restore did not finish. Run 'restore' again, with the backup to get back. $(Get-Content -LiteralPath $marker -Raw)"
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

    Assert-NoInterruptedRestore $DataDirectory
    & $Stack.StartDatabase | Out-Host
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

        $release = & $Stack.GetImageRelease
        $unknown = @()
        foreach ($context in 'playup', 'media') {
            $unknown += @($manifest.migrations.$context) | Where-Object { @($release.migrations.$context) -notcontains $_ }
        }

        if ($unknown.Count -gt 0) {
            throw "This backup (version $($manifest.appVersion)) is newer than the application: unknown migrations $($unknown -join ', '). Install that version first."
        }

        & $Stack.StartDatabase | Out-Host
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
            & $Stack.LoadDatabase (Join-Path $stage 'database.dump') | Out-Host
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
        $marker = Get-RestoreMarker $DataDirectory
        $hint = if ($safety) { "What it was replacing is saved in: $safety" } else { '' }
        # A marker left by an earlier attempt names the data that matters.
        if (Test-Path -LiteralPath $marker) {
            $hint = "$(Get-Content -LiteralPath $marker -Raw)".Trim()
        }
        else {
            Set-Content -LiteralPath $marker -Encoding Ascii -Value $hint
        }

        try {
            & $Stack.SwapDatabase | Out-Host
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
        & $Stack.DiscardPrevious $(if ($safety) { $previousMedia } else { '' }) | Out-Host
        if (-not $safety) {
            Write-Host "Media files that were there before are kept in the media folder, under '$previousMedia'."
        }

        Write-Host "Restored: $Archive"
    }
    finally {
        Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Export-ModuleMember -Function Backup-PlayUp, Restore-PlayUp, Assert-NoInterruptedRestore
