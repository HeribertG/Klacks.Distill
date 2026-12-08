# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Starts the Distill API in the foreground for the supervised first run. Before it starts, it removes the user secret
# Distill:PollingEnabled of the Api project when an older version of this script stored it (that secret switched the automatic
# reading off for good, as an operator kill switch; without it the automatic reading is on, and the owner sets its interval or
# switches it off in the settings of the web UI) and, unless they exist, stores the user secrets
# Distill:TimeZoneId = Europe/Zurich and Distill:NoteLanguage = de (the language in which every note is written; only the fallback, a language chosen in the web UI wins). The Microsoft
# sign-in is built in (the application id ships as the default in appsettings.json). An own application id (MicrosoftSignIn:ClientId,
# not a secret but a local setting) is handled only on request: without a parameter the script never asks for it; it prints a hint
# only when the stored id is empty, because an empty id switches the Microsoft sign-in off. With -MicrosoftEinrichten it asks for an
# own id (Enter skips it); if one is already stored, it first asks whether to replace it (Enter = keep). The API reads this setting
# only at its start, so a new id needs this restart (an id entered in the web UI applies at once and wins).
# `dotnet run --launch-profile http` sets ASPNETCORE_ENVIRONMENT=Development, the only environment that loads user secrets.
# -MicrosoftEinrichten: ask for (or replace) an own Microsoft application id.
# Before the start it builds the web UI (Klacks.Distill.Ui) into the API's wwwroot when the build is missing or older than its sources
# (needs Node.js, and Internet for the first build) and opens the browser at the UI once the API answers; a missing Node.js or a
# failed build only prints a hint, the API starts anyway and an existing older build stays in place (see DistillUi.ps1).
# -OhneBrowser: do not open the browser. -NeuBauen: rebuild the web UI even if it looks up to date.
# Optional local speech recognition: if <SttOrdner>\app\Klacks.Stt.exe exists (default folder: .klacks\stt in the user profile) and
# nothing answers yet at http://127.0.0.1:5095/health, the script starts it hidden, waits up to 30 seconds for the health answer and
# stops it again when Distill ends. A missing installation prints nothing; a failed start only prints a hint (see DistillStt.ps1).
# The API gets that same address in the environment variable Distill__Speech__LocalSttUrl, so it always talks to the Klacks.Stt this
# script starts and the owner never enters an address.
# -SttOrdner: another folder that holds app\ and models\ of Klacks.Stt.

param([switch]$MicrosoftEinrichten, [switch]$OhneBrowser, [switch]$NeuBauen, [string]$SttOrdner)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillApi.ps1')
. (Join-Path $PSScriptRoot 'DistillUi.ps1')
. (Join-Path $PSScriptRoot 'DistillStt.ps1')
if (-not $SttOrdner) { $SttOrdner = $script:DistillSttDefaultFolder }

$pollingKey = 'Distill:PollingEnabled'
$timeZoneKey = 'Distill:TimeZoneId'
$defaultTimeZone = 'Europe/Zurich'
$noteLanguageKey = 'Distill:NoteLanguage'
$defaultNoteLanguage = 'de'
$microsoftClientIdKey = 'MicrosoftSignIn:ClientId'
$microsoftClientIdPattern = '^[A-Za-z0-9][A-Za-z0-9-]{0,99}$'
$guidePath = Join-Path (Split-Path $PSScriptRoot -Parent) 'docs\microsoft-app-registration.md'
$launchProfile = 'http'
$projectPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'Klacks.Distill.Api'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Stop-DistillScript 'Das Programm "dotnet" wurde nicht gefunden. Installiere das .NET 10 SDK und öffne danach ein neues PowerShell-Fenster.'
}
if (-not (Test-Path (Join-Path $projectPath 'Klacks.Distill.Api.csproj'))) {
    Stop-DistillScript "Das Api-Projekt wurde nicht gefunden: $projectPath"
}

$probe = Invoke-DistillApi -Method GET -Path $script:DistillSessionPath -TimeoutSeconds 3
if ($probe.StatusCode -gt 0) {
    Write-Host "Eine Distill-API antwortet bereits unter $($script:DistillBaseUrl)." -ForegroundColor Yellow
    Write-Host 'Wenn du sie nicht mit diesem Skript gestartet hast, beende sie (Strg+C in ihrem Fenster) und starte dieses Skript noch einmal.'
    Write-Host 'Nur so ist sicher, dass die API mit den Einstellungen dieses Skripts läuft.'
    exit 1
}

function Get-StoredSecrets {
    $lines = & dotnet user-secrets list --json --project $projectPath 2>$null
    if ($LASTEXITCODE -ne 0) {
        Stop-DistillScript 'Die gespeicherten Einstellungen (User Secrets) des Api-Projekts konnten nicht gelesen werden.'
    }
    $json = (($lines | Where-Object { $_ -notmatch '^\s*//' }) -join "`n").Trim()
    $stored = @{}
    if (-not $json.StartsWith('{')) { return $stored }
    foreach ($property in (ConvertFrom-Json -InputObject $json).PSObject.Properties) {
        $stored[$property.Name] = $property.Value
    }
    return $stored
}

function Set-StoredSecret {
    param([string]$Key, [string]$Value)
    $null = & dotnet user-secrets set $Key $Value --project $projectPath 2>&1
    if ($LASTEXITCODE -ne 0) {
        Stop-DistillScript "Die Einstellung $Key konnte nicht gespeichert werden."
    }
}

function Remove-StoredSecret {
    param([string]$Key)
    $null = & dotnet user-secrets remove $Key --project $projectPath 2>&1
    if ($LASTEXITCODE -ne 0) {
        Stop-DistillScript "Die Einstellung $Key konnte nicht entfernt werden."
    }
}

function Read-MicrosoftClientId {
    param([string]$Prompt = 'Anwendungs-ID von Microsoft (Enter = später)')
    while ($true) {
        $answer = (Read-Host $Prompt).Trim()
        if ($answer -eq '') { return $null }
        if ($answer -notmatch $microsoftClientIdPattern) {
            Write-Host 'Das sieht nicht wie eine Anwendungs-ID aus. Erlaubt sind nur Buchstaben, Ziffern und Bindestriche, ohne Leerzeichen und ohne Klammern. Kopiere die ID noch einmal aus dem Microsoft-Portal.' -ForegroundColor Yellow
            continue
        }
        $parsed = [guid]::Empty
        if ([guid]::TryParse($answer, [ref]$parsed) -or (Read-DistillYesNo 'Die ID sieht anders aus als üblich (üblich ist ein Muster wie 12345678-abcd-1234-abcd-1234567890ab). Trotzdem verwenden?' $false)) {
            return $answer
        }
    }
}

$storedSecrets = Get-StoredSecrets
$storedKeys = @($storedSecrets.Keys)
if ($storedKeys -contains $pollingKey) {
    Remove-StoredSecret -Key $pollingKey
    Write-Host "Die alte Einstellung $pollingKey = false wurde entfernt: Der automatische Abruf ist damit nicht mehr durch dieses Skript ausgeschaltet (Standard: ein, alle 15 Minuten). Takt und Schalter stellst du in der Weboberfläche ein (Einstellungen, Karte «Automatisch abrufen»)."
}
else {
    Write-Host 'Automatischer Abruf: Schalter und Takt (Standard: ein, alle 15 Minuten) stellst du in der Weboberfläche ein (Einstellungen, Karte «Automatisch abrufen»).'
}
if ($storedKeys -contains $timeZoneKey) {
    Write-Host "Zeitzone: schon eingestellt ($timeZoneKey), bleibt unverändert."
}
else {
    Set-StoredSecret -Key $timeZoneKey -Value $defaultTimeZone
    Write-Host "Zeitzone gesetzt: $defaultTimeZone"
}
if ($storedKeys -contains $noteLanguageKey) {
    Write-Host "Sprache der Notizen: schon eingestellt ($noteLanguageKey), bleibt unverändert."
}
else {
    Set-StoredSecret -Key $noteLanguageKey -Value $defaultNoteLanguage
    Write-Host "Sprache der Notizen gesetzt: $defaultNoteLanguage (Deutsch, egal in welcher Sprache die Mail geschrieben ist)."
}

$clientIdStored = $storedKeys -contains $microsoftClientIdKey
$clientIdEmptied = $clientIdStored -and [string]::IsNullOrWhiteSpace([string]$storedSecrets[$microsoftClientIdKey])
if (-not $MicrosoftEinrichten) {
    if ($clientIdEmptied) {
        Write-Host "Die Anmeldung bei Microsoft ist ausgeschaltet (leere Anwendungs-ID in den gespeicherten Einstellungen, $microsoftClientIdKey). Einschalten: eine eigene Anwendungs-ID in der Weboberfläche unter Einstellungen, Konten, «Erweitert» eintragen oder dieses Skript einmal mit -MicrosoftEinrichten starten." -ForegroundColor Yellow
    }
    elseif ($clientIdStored) {
        Write-Host "Microsoft-Anmeldung: eigene Anwendungs-ID eingestellt ($microsoftClientIdKey), bleibt unverändert."
    }
}
else {
    $askForClientId = $true
    if ($clientIdStored) {
        Write-Host ''
        Write-Host "Microsoft-Anmeldung: Anwendungs-ID schon eingestellt ($microsoftClientIdKey)."
        $askForClientId = Read-DistillYesNo 'Durch eine neue Anwendungs-ID ersetzen? (Enter = behalten)' $false
        if (-not $askForClientId) {
            Write-Host 'Die gespeicherte Anwendungs-ID bleibt unverändert.'
        }
    }
    if ($askForClientId) {
        Write-Host ''
        Write-Host 'Die Anmeldung bei Microsoft (Outlook.com, Hotmail, Microsoft 365) ist in Distill eingebaut. Eine eigene Anwendungs-ID brauchst du nur, wenn du bei Microsoft eine eigene Anwendung registriert hast.'
        Write-Host "Hast du keine eigene ID, drücke einfach Enter. Die Anleitung zur eigenen Registrierung steht in $guidePath; du brauchst dafür ein Verzeichnis bei Microsoft, nicht zwingend ein Azure-Abonnement."
        $clientIdPrompt = if ($clientIdStored) { 'Neue Anwendungs-ID von Microsoft (Enter = alte behalten)' } else { 'Anwendungs-ID von Microsoft (Enter = später)' }
        $clientId = Read-MicrosoftClientId -Prompt $clientIdPrompt
        if ($clientId) {
            Set-StoredSecret -Key $microsoftClientIdKey -Value $clientId
            Write-Host 'Anwendungs-ID gespeichert (nur auf diesem Rechner, in den User Secrets des Api-Projekts).'
        }
        elseif ($clientIdStored) {
            Write-Host 'Die gespeicherte Anwendungs-ID bleibt unverändert.'
        }
        else {
            Write-Host 'Keine eigene Anwendungs-ID eingetragen: Es gilt der Standard von Distill.'
        }
    }
}

Write-Host ''
Update-DistillUi -Force:$NeuBauen
$uiAvailable = Test-Path -LiteralPath (Join-Path $projectPath 'wwwroot\index.html')
$uiAddress = "$($script:DistillBaseUrl.TrimEnd('/'))/"

Write-Host ''
$sttProcess = $null
$browserJob = $null
$previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
$previousSttUrl = $env:Distill__Speech__LocalSttUrl
try {
    $sttProcess = Start-DistillStt -SttFolder $SttOrdner

    Write-Host ''
    Write-Host "Die API startet jetzt und lauscht danach unter $($script:DistillBaseUrl)." -ForegroundColor Green
    Write-Host 'Beim ersten Start kann das eine Minute dauern (Build). Sobald unten "Now listening on" steht, ist sie bereit.'
    Write-Host 'Dieses Fenster bleibt offen und zeigt das Protokoll der API.'
    Write-Host 'Beenden: Strg+C in diesem Fenster.' -ForegroundColor Green
    if ($uiAvailable -and -not $OhneBrowser) {
        Write-Host "Sobald die API bereit ist, öffnet sich der Browser mit Distill ($uiAddress). Dort richtest du alles ein; das Fenster hier bleibt offen."
        Write-Host "Merke dir genau diese Adresse als Lesezeichen: $uiAddress (mit 127.0.0.1, nicht mit localhost; die Anmeldung gilt nur für diesen Namen)."
        Write-Host 'Die Skripte smoke-setup.ps1 und smoke-run.ps1 gehen weiterhin.'
    }
    elseif ($uiAvailable) {
        Write-Host "Öffne danach im Browser: $uiAddress (mit 127.0.0.1, nicht mit localhost; die Anmeldung gilt nur für diesen Namen)."
    }
    else {
        Write-Host 'Ohne Weboberfläche: zweites PowerShell-Fenster öffnen und smoke-setup.ps1 ausführen.'
    }
    Write-Host ''

    if ($uiAvailable -and -not $OhneBrowser) {
        $browserJob = Start-DistillBrowserWhenReady
    }

    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:Distill__Speech__LocalSttUrl = "$($script:DistillSttAddress.TrimEnd('/'))/"
    & dotnet run --project $projectPath --launch-profile $launchProfile
}
finally {
    $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
    $env:Distill__Speech__LocalSttUrl = $previousSttUrl
    Stop-DistillStt -Process $sttProcess -AppFolder (Join-Path $SttOrdner $script:DistillSttAppSubfolder)
    Stop-DistillBrowserJob -Job $browserJob
}
