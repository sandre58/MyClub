<#
.SYNOPSIS
    Starts and stops the Play'Up production stack (Docker).
.DESCRIPTION
    start  Creates the settings file on first use, prepares a new database, starts the application and
           waits until it is ready. An existing database is never migrated.
    stop   Stops the containers. Data stays in the Docker volumes.
.PARAMETER Build
    Builds the image from this clone of the repository first.
.PARAMETER DataDirectory
    Folder of the settings file, outside the installation. Default: PlayUp in the local application data.
#>
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('start', 'stop')]
    [string] $Command,
    [switch] $Build,
    [string] $DataDirectory = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'PlayUp')
)

# Must run on Windows PowerShell 5.1.
Set-StrictMode -Version 2
$ErrorActionPreference = 'Stop'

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

function Get-PublishedPort {
    $line = @(Get-Content $settingsFile) -match '^PLAYUP_PORT=' | Select-Object -Last 1
    if ($env:PLAYUP_PORT) { return $env:PLAYUP_PORT }
    if ($line) { return $line.Split('=', 2)[1].Trim().Trim('"', "'") }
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

if (-not (Test-Path $settingsFile)) {
    if ($Command -eq 'stop') {
        Write-Host 'Nothing to stop: Play''Up was never started.'
        exit 0
    }

    New-Settings
}

if ($Command -eq 'stop') {
    Invoke-Compose stop
    exit 0
}

if ($Build) {
    Invoke-Compose build app
}

Invoke-Compose up --detach --wait postgres

# The Media history table is the last thing a first migration creates.
$isNew = Invoke-Compose exec -T postgres psql -U playup -d playup -tAc "select to_regclass('media.__ef_migrations_history') is null"
if ("$isNew".Trim() -eq 't') {
    Invoke-Compose run --rm migrate
}

Invoke-Compose up --detach app

$address = "http://127.0.0.1:$(Get-PublishedPort)"
if (-not (Test-Ready "$address/health/ready")) {
    Invoke-Compose logs --tail 20 app
    Invoke-Compose stop app
    throw "Play'Up is not ready, see the log above. An existing database is never migrated by 'start': go back to the previous version."
}

Write-Host "Play'Up is ready: $address"
