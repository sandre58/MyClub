<#
.SYNOPSIS
    Installs a portable package into folders with spaces and accents, then backs up, restores,
    restarts and updates it.
.PARAMETER Package
    The folder of the version.
.PARAMETER Previous
    The folder of an earlier version: installed first, then updated to the package.
.PARAMETER Version
    The version the application must report when it starts.
.PARAMETER ForeignBackup
    A backup made by the Docker stack, which must restore here.
.PARAMETER BackupOutput
    Receives a backup made here, for the Docker stack to restore.
#>
param(
    [Parameter(Mandatory = $true)] [string] $Package,
    [string] $Previous,
    [string] $Version,
    [string] $ForeignBackup,
    [string] $BackupOutput
)

Set-StrictMode -Version 2
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http

$onWindows = [Environment]::OSVersion.Platform -eq 'Win32NT'
$url = 'http://127.0.0.1:5290'
$package = (Resolve-Path -LiteralPath $Package).Path
$first = if ($Previous) { (Resolve-Path -LiteralPath $Previous).Path } else { $package }
$work = Join-Path ([System.IO.Path]::GetTempPath()) ("Play Up essai $([char]0x00E9) " + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$install = Join-Path $work 'program'
$data = Join-Path $work 'data'
$copies = Join-Path $work 'copies'
New-Item -ItemType Directory -Force -Path $copies | Out-Null

# Run as a user would, in another process.
function Get-PlayUpShell {
    $bypass = @()
    if ($onWindows) { $bypass = @('-ExecutionPolicy', 'Bypass') }
    return @{ Path = (Get-Process -Id $PID).Path; Bypass = $bypass }
}

function Invoke-PlayUp([string] $folder, [string] $command, [string] $path, [string] $installDir, [string] $dataDir) {
    $script = Join-Path $folder 'playup.ps1'
    $options = @($command)
    if ($path) { $options += $path }
    $options += @('-InstallDirectory', $(if ($installDir) { $installDir } else { $install }), '-DataDirectory', $(if ($dataDir) { $dataDir } else { $data }))
    if ($command -eq 'backup') { $options += @('-CopyTo', $copies) }
    # Not through playup.cmd: cmd.exe mangles a command line that holds several quoted arguments.
    $shell = Get-PlayUpShell
    & $shell.Path -NoProfile @($shell.Bypass) -File $script @options | Out-Host

    if ($LASTEXITCODE -ne 0) { throw "'$command' failed with exit code $LASTEXITCODE." }
}

function Invoke-PlayUpExpectFailure([string] $folder, [string] $command, [string] $installDir, [string] $dataDir, [string] $pattern) {
    $script = Join-Path $folder 'playup.ps1'
    $options = @($command, '-InstallDirectory', $installDir, '-DataDirectory', $dataDir)
    $shell = Get-PlayUpShell
    $output = ''
    $exitCode = 0
  # A failing child prints to stderr; with Stop, that would abort this verifier.
  $previous = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $output = & $shell.Path -NoProfile @($shell.Bypass) -File $script @options 2>&1 | Out-String
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }

    if ($exitCode -eq 0) { throw "'$command' was expected to fail for install/data paths." }
    if ($output -notmatch $pattern) { throw "unexpected refusal: $output" }
}

function Assert([bool] $condition, [string] $message) {
    if (-not $condition) { throw $message }
}

function Get-PortableRelease([string] $folder) {
    return Get-Content -LiteralPath (Join-Path $folder 'app/release.json') -Raw | ConvertFrom-Json
}

function Test-CandidateIntroducesMigrationsBeyondPrevious([string] $candidateFolder, [string] $previousFolder) {
    $candidate = Get-PortableRelease $candidateFolder
    $previous = Get-PortableRelease $previousFolder
    foreach ($context in @('playup', 'media')) {
        foreach ($migration in @($candidate.migrations.$context)) {
            if (@($previous.migrations.$context) -notcontains $migration) {
                return $true
            }
        }
    }

    return $false
}

function Add-Competition([string] $name) {
    Invoke-RestMethod -Method Post -Uri "$url/api/competitions" -ContentType 'application/json' -Body "{`"name`":`"$name`"}" -UseBasicParsing | Out-Null
}

function Test-Competition([string] $name) {
    return (Invoke-WebRequest -Uri "$url/api/competitions" -UseBasicParsing).Content.Contains($name)
}

function Send-Media {
    $pixel = [Convert]::FromBase64String('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==')
    $client = New-Object System.Net.Http.HttpClient
    try {
        $content = New-Object System.Net.Http.MultipartFormDataContent
        $file = New-Object System.Net.Http.ByteArrayContent(, $pixel)
        $file.Headers.ContentType = 'image/png'
        $content.Add($file, 'file', 'pixel.png')
        $response = $client.PostAsync("$url/api/media", $content).Result
        Assert $response.IsSuccessStatusCode "the upload answered $($response.StatusCode)"
        return ($response.Content.ReadAsStringAsync().Result | ConvertFrom-Json).id
    }
    finally {
        $client.Dispose()
    }
}

function Test-Media([string] $id) {
    return (Invoke-WebRequest -Uri "$url/api/media/$id/content" -UseBasicParsing).StatusCode -eq 200
}

try {
    # The launcher runs; nothing is installed in the default folders yet.
    if ($onWindows) {
        & (Join-Path $package 'playup.cmd') stop
        Assert ($LASTEXITCODE -eq 0) 'playup.cmd failed'
    }

    $badInstall = Join-Path $work 'bad-install'
    $badData = Join-Path $badInstall 'nested-data'
    New-Item -ItemType Directory -Force -Path $badData | Out-Null
    Invoke-PlayUpExpectFailure $package 'stop' $badInstall $badData 'must be separate'
    Invoke-PlayUpExpectFailure $package 'stop' $badInstall $badInstall 'must be separate'

    Invoke-PlayUp $first 'install'
    Assert ((Invoke-WebRequest -Uri "$url/" -UseBasicParsing).Content -match '(?i)<!doctype html>') 'the web client is not served'
    if ($onWindows) {
        $listening = @(Get-NetTCPConnection -State Listen -LocalPort 5290, 5442)
        Assert ($listening.Count -ge 2) 'the application or the database does not listen'
        Assert (@($listening | Where-Object { $_.LocalAddress -ne '127.0.0.1' }).Count -eq 0) 'something listens beyond loopback'
    }

    Add-Competition 'Portable check'
    $media = Send-Media

    Invoke-PlayUp $install 'backup'
    $backup = @(Get-ChildItem -LiteralPath $copies -Filter '*.zip')[0].FullName
    Assert (Test-Competition 'Portable check') 'the application did not restart after the backup'

    Add-Competition 'Added after the backup'
    Invoke-PlayUp $install 'restore' $backup
    Assert (Test-Competition 'Portable check') 'the restore lost the competition'
    Assert (-not (Test-Competition 'Added after the backup')) 'the restore merged the data'
    Assert (Test-Media $media) 'the restore lost the media file'

    Invoke-PlayUp $install 'stop'
    Invoke-PlayUp $install 'start'
    Assert ((Test-Competition 'Portable check') -and (Test-Media $media)) 'the data did not survive a restart'

    Invoke-PlayUp $package 'update'
    if ($Version) {
        $log = Get-Content -LiteralPath (Join-Path $data 'logs/host.log') -Raw
        Assert ($log.Contains("`"Version`":`"$Version")) "the application does not report version $Version"
    }

    Assert ((Test-Competition 'Portable check') -and (Test-Media $media)) 'the update lost data'
    Assert (Test-Path -LiteralPath "$install.previous") 'the previous program folder was not kept'

    if ($Previous) {
        $previousFolder = (Resolve-Path -LiteralPath $Previous).Path
        if (Test-CandidateIntroducesMigrationsBeyondPrevious $package $previousFolder) {
            Invoke-PlayUpExpectFailure $previousFolder 'update' $install $data 'newer than version'
            Assert ((Test-Competition 'Portable check') -and (Test-Media $media)) 'a refused downgrade left data unavailable'
        }
        else {
            Write-Host (
                'Skipping downgrade-rejection check: candidate app/release.json migrations match -Previous; ' +
                'Assert-DatabaseSupportedByRelease would not refuse this update.')
        }
    }

    if ($ForeignBackup) {
        Invoke-PlayUp $install 'restore' (Resolve-Path -LiteralPath $ForeignBackup).Path
        Assert (Test-Competition 'Stack check') 'the Docker backup did not restore'
        Assert (@(Get-ChildItem -LiteralPath (Join-Path $data 'media') -File).Count -eq 1) 'the Docker media file is missing'
        Invoke-PlayUp $install 'restore' $backup
    }

    if ($BackupOutput) {
        New-Item -ItemType Directory -Force -Path $BackupOutput | Out-Null
        Copy-Item -LiteralPath $backup -Destination (Join-Path $BackupOutput 'portable.zip')
    }

    Write-Host 'ok portable package'
}
catch {
    foreach ($log in Get-ChildItem -LiteralPath (Join-Path $data 'logs') -ErrorAction SilentlyContinue) {
        Write-Host "--- $($log.Name)"
        Get-Content -LiteralPath $log.FullName -Tail 30 | Out-Host
    }

    throw
}
finally {
    if (Test-Path -LiteralPath (Join-Path $install 'playup.ps1')) {
        try { Invoke-PlayUp $install 'stop' } catch { Write-Warning $_ }
    }

    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
