#!/usr/bin/env pwsh
# softhouse - local docker compose stack (PowerShell 7+). Same commands as start.sh - keep the two in step.
#   ./start.ps1 -InitEnv     # once: .env from .env-sample
#   ./start.ps1              # up, status, addresses
#   ./start.ps1 -Logs rabbitmq
#   ./start.ps1 -Migrate sales -DryRun
#   ./start.ps1 -Aspire      # instead of compose: everything, hosts and gateway included, in the Aspire dashboard
[CmdletBinding(DefaultParameterSetName = 'Up')]
param(
    [Parameter(ParameterSetName = 'Up')][Alias('b')][switch]$Build,
    [Parameter(ParameterSetName = 'Up')][Alias('f')][switch]$Foreground,
    [Parameter(ParameterSetName = 'Logs')][Alias('l')][switch]$Logs,
    [Parameter(ParameterSetName = 'Logs', Position = 0)][string]$Service,
    [Parameter(ParameterSetName = 'Status')][Alias('ps')][switch]$Status,
    [Parameter(ParameterSetName = 'Config')][switch]$Config,
    [Parameter(ParameterSetName = 'StopService')][Alias('s')][string]$StopService,
    [Parameter(ParameterSetName = 'Restart')][Alias('r')][string]$Restart,
    [Parameter(ParameterSetName = 'Migrate')][Alias('m')][switch]$Migrate,
    [Parameter(ParameterSetName = 'Migrate', Position = 0)][ValidateSet('sales', 'operations', 'all')][string]$Target = 'all',
    [Parameter(ParameterSetName = 'Migrate')][switch]$DryRun,
    [Parameter(ParameterSetName = 'InitEnv')][switch]$InitEnv,
    [Parameter(ParameterSetName = 'Stop')][switch]$Stop,
    [Parameter(ParameterSetName = 'Clean')][Alias('c')][switch]$Clean,
    [Parameter(ParameterSetName = 'Aspire')][switch]$Aspire,
    [Parameter(ParameterSetName = 'AspireReset')][switch]$AspireReset
)

$ErrorActionPreference = 'Stop'

# ================================ SETTINGS ================================
$Title = 'softhouse - local stack'
$DefaultLogService = 'postgres'
$AspireAppHost = '../src/platform/SoftHouse.AppHost/SoftHouse.AppHost.csproj'
$AspireVolume = 'softhouse-aspire-postgres'   # the name in AppHost.cs

function Show-Endpoints {
    $envFile = Read-EnvFile
    $pg = $envFile['PostgresPort'] ?? '5442'
    $amqp = $envFile['RabbitMqPort'] ?? '5682'
    $ui = $envFile['RabbitMqManagementPort'] ?? '15682'
    Write-Host 'Endpoints:'
    Write-Host "  PostgreSQL:  127.0.0.1:$pg   (databases softhouse_sales, softhouse_operations)"
    Write-Host "  RabbitMQ:    127.0.0.1:$amqp   (vhost softhouse)"
    Write-Host "  RabbitMQ UI: http://127.0.0.1:$ui   (user: $($envFile['RabbitMqUser'] ?? 'softhouse'))"
    Write-Host "  Redis:       127.0.0.1:$($envFile['RedisPort'] ?? '6389')"
    Write-Host "  Keycloak:    http://localhost:$($envFile['KeycloakPort'] ?? '5125')/admin   (user: admin; demo accounts: docs/login.md)"
    Write-Host ''
    Write-Host 'Databases are migrated on up (sales-migrator, operations-migrator); again: ./start.ps1 -Migrate [target]'
    Write-Host 'Hosts run with dotnet run for now, e.g.: dotnet run --project ../src/sales-service/SoftHouse.Sales.Api'
}
# ==========================================================================

Set-Location -Path $PSScriptRoot

# Aspire has its own containers and needs neither compose nor .env.
if ($Aspire) {
    if (-not (Get-Command aspire -ErrorAction SilentlyContinue)) {
        [Console]::Error.WriteLine('Aspire CLI not found: dotnet tool install --global Aspire.Cli')
        exit 1
    }
    & aspire run --apphost $AspireAppHost
    exit $LASTEXITCODE
}
if ($AspireReset) {
    $answer = Read-Host "Delete Aspire's databases (volume $AspireVolume)? [y/N]"
    if ($answer -ne 'y') { Write-Host 'Nothing deleted.'; exit 0 }
    # Fails while the AppHost runs: stop it first (Ctrl+C or aspire stop).
    & docker volume rm -f $AspireVolume
    exit $LASTEXITCODE
}

# Compose v2 plugin, otherwise the standalone binary.
$composeCmd = @('docker', 'compose')
& docker compose version *> $null
if ($LASTEXITCODE -ne 0) {
    if (Get-Command docker-compose -ErrorAction SilentlyContinue) { $composeCmd = @('docker-compose') }
    else { throw 'Docker Compose not found.' }
}

function Invoke-Compose {
    # Arguments as an array (-Arguments @('logs','-f',...)), so PowerShell does not take -f/-d/-v as its own.
    param([Parameter(Mandatory)][string[]]$Arguments)
    $exe = $composeCmd[0]
    $rest = @($composeCmd | Select-Object -Skip 1) + $Arguments
    & $exe @rest
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

# For the summary only - compose reads .env by itself.
function Read-EnvFile {
    $values = @{}
    if (Test-Path .env) {
        foreach ($line in Get-Content .env) {
            if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)$') { $values[$Matches[1]] = $Matches[2] }
        }
    }
    return $values
}

function Assert-EnvFile {
    if (-not (Test-Path .env) -and (Test-Path .env-sample)) {
        [Console]::Error.WriteLine('Missing .env - run: ./start.ps1 -InitEnv  (copies .env-sample)')
        exit 1
    }
}

switch ($PSCmdlet.ParameterSetName) {
    'Logs' {
        $name = if ($Service) { $Service } else { $DefaultLogService }
        Invoke-Compose -Arguments @('logs', '-f', $name); exit 0
    }
    'Status' { Invoke-Compose -Arguments @('ps', '-a'); exit 0 }
    'Config' { Assert-EnvFile; Invoke-Compose -Arguments @('config', '-q'); Write-Host 'Compose file OK'; exit 0 }
    'StopService' { Invoke-Compose -Arguments @('stop', $StopService); exit 0 }
    'Restart' {
        Assert-EnvFile
        Invoke-Compose -Arguments @('up', '-d', '--build', '--no-deps', '--force-recreate', $Restart); exit 0
    }
    'Migrate' {
        Assert-EnvFile
        $targets = if ($Target -eq 'all') { @('sales', 'operations') } else { @($Target) }
        Invoke-Compose -Arguments @('build', 'sales-migrator')
        foreach ($t in $targets) {
            Write-Host "== $t"
            $runArgs = @('run', '--rm', "$t-migrator", '--target', $t)
            if ($DryRun) { $runArgs += '--dry-run' }
            Invoke-Compose -Arguments $runArgs
        }
        exit 0
    }
    'InitEnv' {
        if (Test-Path .env) { Write-Host '.env already exists - not overwriting'; exit 0 }
        Copy-Item .env-sample .env
        Write-Host '.env created from .env-sample - review the values'; exit 0
    }
    'Stop' { Invoke-Compose -Arguments @('down'); exit 0 }
    'Clean' {
        Write-Host 'Removing containers and volumes...'
        Invoke-Compose -Arguments @('down', '-v', '--remove-orphans')
        Write-Host 'Clean complete.'; exit 0
    }
}

# Up
Assert-EnvFile

Write-Host '=========================================='
Write-Host "  $Title"
Write-Host '=========================================='
Write-Host ''

$upArgs = @('up')
if ($Build) { $upArgs += '--build' }
if (-not $Foreground) { $upArgs += '-d' }

Write-Host 'Starting services...'
Invoke-Compose -Arguments $upArgs

if (-not $Foreground) {
    Write-Host ''
    Invoke-Compose -Arguments @('ps', '-a', '--format', "table {{.Service}}`t{{.Status}}")
    Write-Host ''
    Show-Endpoints
    Write-Host ''
    Write-Host 'Commands: ./start.ps1 -Logs [svc] | -Status | -Stop | -Clean | Get-Help ./start.ps1'
}
