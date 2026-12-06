# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Forgotten Distill password: removes the one owner account directly in the database, so that the first-start setup appears again
# (in the browser and in smoke-setup.ps1). Local access to this machine's database is the proof of ownership. Mailboxes, notes,
# bulk and failed messages, LLM providers with their keys and all settings stay untouched; every open session ends at once, because
# the session rows (owner_session) and the MCP tokens belong to the owner row and are deleted with it. The authenticator (its secret
# and last step are columns of the owner row) the recovery codes (owner_recovery_code) and the passkeys (owner_passkey), which both belong to the owner row, go
# with it too, so every way in is reset and the setup sets up a new authenticator. In the same statement every lock
# of the sign-in brake is lifted (auth_throttle is emptied) and one row "SignInReset" is written to the sign-in log (sign_in_event,
# which stays otherwise). The connection string is read from the user secrets of the Api project
# (ConnectionStrings:Default) and never printed; its password reaches psql only through PGPASSWORD for each single call. Every
# database other than "distill" is refused.
#
# -Pruefen: only check the connection and whether an owner exists; change nothing.

param([switch]$Pruefen)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillApi.ps1')

$projectPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'Klacks.Distill.Api'
$connectionStringKey = 'ConnectionStrings:Default'
$allowedDatabase = 'distill'
$defaultHost = 'localhost'
$defaultPort = '5432'
$psqlSearchPatterns = @('C:\PostgreSQL\*\bin\psql.exe', 'C:\Program Files\PostgreSQL\*\bin\psql.exe')
$countSql = 'SELECT count(*) FROM owner_account;'
$signInResetKind = 10
$succeededOutcome = 0
$unknownPlatform = 0
$otherBrowser = 0
$deleteSql = "WITH removed AS (DELETE FROM owner_account RETURNING 1), unlocked AS (DELETE FROM auth_throttle RETURNING 1), " +
    "logged AS (INSERT INTO sign_in_event (id, occurred_utc, kind, outcome, device_platform, device_browser) " +
    "VALUES (gen_random_uuid(), now(), $signInResetKind, $succeededOutcome, $unknownPlatform, $otherBrowser) RETURNING 1) " +
    "SELECT count(*) FROM removed;"
$hostKeys = @('Host', 'Server')
$portKeys = @('Port')
$databaseKeys = @('Database')
$userKeys = @('Username', 'User ID', 'User Name', 'UserId')
$passwordKeys = @('Password')

function Get-DistillConnectionString {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        Stop-DistillScript 'Das Programm "dotnet" wurde nicht gefunden. Installiere das .NET 10 SDK und öffne danach ein neues PowerShell-Fenster.'
    }
    $lines = & dotnet user-secrets list --json --project $projectPath 2>$null
    if ($LASTEXITCODE -ne 0) {
        Stop-DistillScript 'Die gespeicherten Einstellungen (User Secrets) des Api-Projekts konnten nicht gelesen werden.'
    }
    $json = (($lines | Where-Object { $_ -notmatch '^\s*//' }) -join "`n").Trim()
    $secrets = if ($json.StartsWith('{')) { ConvertFrom-Json -InputObject $json -AsHashtable } else { @{} }
    if (-not $secrets.ContainsKey($connectionStringKey) -or [string]::IsNullOrWhiteSpace([string]$secrets[$connectionStringKey])) {
        Stop-DistillScript "In den User Secrets des Api-Projekts ist keine Datenbank-Verbindung eingetragen ($connectionStringKey)."
    }
    return [string]$secrets[$connectionStringKey]
}

function Get-ConnectionPart {
    param([Parameter(Mandatory)][System.Data.Common.DbConnectionStringBuilder]$Builder, [Parameter(Mandatory)][string[]]$Keys)
    foreach ($key in $Keys) {
        $value = $null
        if ($Builder.TryGetValue($key, [ref]$value) -and -not [string]::IsNullOrWhiteSpace([string]$value)) { return [string]$value }
    }
    return $null
}

function Find-Psql {
    $command = Get-Command psql.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    foreach ($pattern in $psqlSearchPatterns) {
        $found = Get-ChildItem -Path $pattern -ErrorAction SilentlyContinue |
            Sort-Object { [int]($_.Directory.Parent.Name -replace '\D', '') } -Descending |
            Select-Object -First 1
        if ($found) { return $found.FullName }
    }
    return $null
}

function Invoke-OwnerSql {
    param([Parameter(Mandatory)][string]$Sql)
    $previous = $env:PGPASSWORD
    $env:PGPASSWORD = $script:dbPassword
    try {
        $output = & $script:psql -h $script:dbHost -p $script:dbPort -U $script:dbUser -d $script:dbName -w -v ON_ERROR_STOP=1 -tAq -c $Sql 2>$null
        if ($LASTEXITCODE -ne 0) { return $null }
        $number = 0
        if ([int]::TryParse((@($output) | Select-Object -Last 1).Trim(), [ref]$number)) { return $number }
        return $null
    }
    finally {
        $env:PGPASSWORD = $previous
    }
}

Write-Host ''
Write-Host '=== Distill: Passwort zurücksetzen ===' -ForegroundColor Cyan
Write-Host 'Dieses Skript entfernt das Distill-Konto, also dein Distill-Passwort, die Authenticator-App-Verbindung und die Wiederherstellungscodes, direkt in der Datenbank «distill».'
Write-Host 'Danach verlangt Distill beim nächsten Öffnen im Browser oder in smoke-setup.ps1, dass du ein neues Passwort festlegst.'
Write-Host 'Unverändert bleiben: deine Postfächer, alle Notizen, die abgelegten und aufgegebenen Mails, die KI-Anbieter mit ihren Schlüsseln und alle Einstellungen.'
Write-Host 'Wer gerade angemeldet ist (Browser, Skripte), ist danach sofort abgemeldet, und alle Anmeldesperren nach falschen Passwörtern sind aufgehoben.'
Write-Host 'Du darfst das, weil du Zugriff auf die Datenbank dieses Rechners hast; genau das ist hier der Nachweis, dass Distill dir gehört.'
Write-Host ''

$builder = [System.Data.Common.DbConnectionStringBuilder]::new()
$connectionString = Get-DistillConnectionString
try {
    $builder.set_ConnectionString($connectionString)
}
catch {
    Stop-DistillScript 'Die eingetragene Datenbank-Verbindung (User Secrets) ist nicht lesbar. Es wurde nichts geändert.'
}
$connectionString = $null
$script:dbName = Get-ConnectionPart $builder $databaseKeys
$script:dbHost = (Get-ConnectionPart $builder $hostKeys) ?? $defaultHost
$script:dbPort = (Get-ConnectionPart $builder $portKeys) ?? $defaultPort
$script:dbUser = Get-ConnectionPart $builder $userKeys
$script:dbPassword = Get-ConnectionPart $builder $passwordKeys
$builder.Clear()
$builder = $null

if ($script:dbName -cne $allowedDatabase) {
    Stop-DistillScript ("Die eingetragene Datenbank heisst nicht «{0}». Dieses Skript ändert nur die Datenbank «{0}» und bricht deshalb ab; es wurde nichts geändert." -f $allowedDatabase)
}
if (-not $script:dbUser) {
    Stop-DistillScript 'In der Datenbank-Verbindung fehlt der Benutzername. Es wurde nichts geändert.'
}

$script:psql = Find-Psql
if (-not $script:psql) {
    Stop-DistillScript 'Das Programm psql.exe (gehört zu PostgreSQL) wurde nicht gefunden. Es liegt meist unter C:\PostgreSQL\<Version>\bin. Es wurde nichts geändert.'
}

$count = Invoke-OwnerSql $countSql
if ($null -eq $count) {
    Stop-DistillScript ("Die Datenbank «distill» auf {0}, Port {1}, war nicht erreichbar, oder die Tabelle für das Konto fehlt noch. Läuft PostgreSQL? Fehlt die Tabelle, starte die Distill-API einmal mit start-distill.ps1; sie richtet die Datenbank beim Start ein. Es wurde nichts geändert." -f $script:dbHost, $script:dbPort)
}
if ($count -eq 0) {
    Write-Host 'Es gibt im Moment kein Distill-Passwort. Du kannst gleich ein neues festlegen: im Browser oder mit smoke-setup.ps1.' -ForegroundColor Green
    exit 0
}
if ($Pruefen) {
    Write-Host 'Prüfung: Die Verbindung klappt, und es gibt ein Distill-Konto. Es wurde nichts geändert (Schalter -Pruefen).' -ForegroundColor Green
    exit 0
}
if (-not (Read-DistillYesNo 'Das Distill-Passwort jetzt zurücksetzen?' $false)) {
    Write-Host 'Abgebrochen. Es wurde nichts geändert.' -ForegroundColor Yellow
    exit 0
}

$removed = Invoke-OwnerSql $deleteSql
$script:dbPassword = $null
if ($null -eq $removed) {
    Stop-DistillScript 'Das Zurücksetzen hat nicht geklappt; es wurde nichts geändert. Versuche es noch einmal; läuft PostgreSQL?'
}
Write-Host 'Erledigt: Das Distill-Passwort, die Authenticator-App-Verbindung und die Wiederherstellungscodes sind entfernt.' -ForegroundColor Green
Write-Host 'Den alten Eintrag «Distill» in deiner Authenticator-App kannst du löschen; er gilt nicht mehr.'
Write-Host 'Als Nächstes: Öffne Distill im Browser oder starte smoke-setup.ps1 und lege ein neues Passwort fest (12 bis 128 Zeichen).'
Write-Host 'Die API musst du dafür nicht neu starten.'
Write-Host 'Alle Einstellungen bleiben. Prüfe nach der Einrichtung, was ein Fremder geändert haben könnte: den Empfänger der Benachrichtigungen (Einstellungen, «Benachrichtigungen»), die KI-Anbieter und ihre Adressen (Einstellungen, «KI»), die Konten und die MCP-Einstellungen.' -ForegroundColor Yellow
