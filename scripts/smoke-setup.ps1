# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Interactive and repeatable setup for the first supervised run, run by the owner while the API runs: picks the LLM provider
# (key, enable), adds a model and makes it the default, and creates the IMAP mailbox account. Secrets are read as SecureString,
# sent once in a request body and never printed or stored by this script.
#
# Calls: GET /api/llm/providers, PUT /api/llm/providers/{id}, GET /api/llm/models, POST /api/llm/models,
#        PUT /api/llm/models/{id}/default, GET /api/source-accounts, POST /api/source-accounts

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillApi.ps1')

$defaultImapSslPort = 993
$defaultImapStartTlsPort = 143
$minPort = 1
$maxPort = 65535
$maxModelIdLength = 100
$maxNameLength = 200
$maxHostLength = 255
$modelIdUnsafeCharacters = '[^A-Za-z0-9._-]'

$providerUpdateMessages = @{
    404 = 'Diesen Anbieter kennt die API nicht.'
    400 = 'Die API hat die Änderung am Anbieter abgelehnt. Entweder ist sein gespeicherter Endpunkt nicht erlaubt (Anbieter mit Schlüssel brauchen eine HTTPS-Adresse) oder der Schlüssel ist zu lang (höchstens 800 Zeichen).'
}
$modelListMessages = @{
    500 = 'Die API konnte die Modelle nicht lesen (interner Fehler). Schau im Fenster der API nach.'
}
$modelAddMessages = @{
    404 = 'Der Anbieter ist der API nicht bekannt, das Modell wurde nicht angelegt.'
    400 = 'Die API hat das Modell abgelehnt: Modell-ID oder Anzeigename sind leer oder zu lang (höchstens 100 beziehungsweise 200 Zeichen).'
}
$modelDefaultMessages = @{
    404 = 'Die API kennt dieses Modell nicht, es konnte nicht zum Standard werden.'
    409 = 'Das Modell kann nicht Standard werden: Der Anbieter ist nicht aktiviert, es fehlt ein Schlüssel oder ein erlaubter Endpunkt, oder das Modell selbst ist deaktiviert. Die API kann ein deaktiviertes Modell nicht wieder aktivieren.'
}
$accountCreateMessages = @{
    400 = 'Die API hat die Postfach-Angaben abgelehnt: Ein Feld ist leer oder zu lang, oder der Port liegt nicht zwischen 1 und 65535. Das Postfach wurde nicht angelegt.'
    500 = 'Beim Anlegen des Postfachs ist in der API ein interner Fehler aufgetreten. Mögliche Ursachen: die eingestellte Zeitzone (Distill:TimeZoneId) oder der Schlüsselspeicher für Passwörter. Der Fehlertyp steht im Fenster der API. Das Postfach wurde vermutlich nicht angelegt.'
}

function ConvertTo-InternalModelId {
    param([string]$ProviderId, [string]$ApiModelId)
    $safe = [regex]::Replace($ApiModelId, $modelIdUnsafeCharacters, '-')
    $combined = "$ProviderId-$safe"
    if ($combined.Length -gt $maxModelIdLength) { return $combined.Substring(0, $maxModelIdLength) }
    return $combined
}

function Test-ProviderUsable {
    param($Provider)
    return [bool]($Provider.isEnabled -and (-not $Provider.requiresApiKey -or $Provider.hasApiKey))
}

function Get-KeyStatusText {
    param($Provider)
    if (-not $Provider.requiresApiKey) { return 'nicht nötig' }
    return $(if ($Provider.hasApiKey) { 'gespeichert' } else { 'fehlt' })
}

Write-Host ''
Write-Host '=== Distill: Einrichtung für den ersten Probelauf ===' -ForegroundColor Cyan
Assert-DistillApiRunning
Write-Host "Die API antwortet unter $($script:DistillBaseUrl)." -ForegroundColor Green

# ---------------------------------------------------------------- LLM

$providers = Get-DistillList '/api/llm/providers'
$models = Get-DistillList '/api/llm/models' $modelListMessages
$currentDefault = @($models | Where-Object { $_.isDefault }) | Select-Object -First 1
$configureLlm = $true
if ($currentDefault) {
    $currentProvider = @($providers | Where-Object { $_.providerId -eq $currentDefault.providerId }) | Select-Object -First 1
    if ($currentProvider -and $currentDefault.isEnabled -and (Test-ProviderUsable $currentProvider)) {
        Write-Host ''
        Write-Host ("Es ist schon ein Standardmodell eingerichtet: {0} (Anbieter {1})." -f
            (ConvertTo-DistillScreenText $currentDefault.modelName), (ConvertTo-DistillScreenText $currentProvider.providerName))
        $configureLlm = -not (Read-DistillYesNo 'Dieses Modell behalten und den KI-Teil überspringen?' $true)
    }
}

$chosenProviderId = $null
$chosenModelId = $null
$chosenModelName = $null
if (-not $configureLlm) {
    $chosenProviderId = $currentDefault.providerId
    $chosenModelId = $currentDefault.modelId
    $chosenModelName = $currentDefault.modelName
}
else {
    Write-Host ''
    Write-Host '--- KI-Anbieter ---' -ForegroundColor Cyan
    Write-Host 'Wichtig: Der Anbieter, den du jetzt wählst, erhält Absender, Betreff und Text der Mails, die Distill zusammenfasst (als Massenmail erkannte Mails wie Newsletter werden nicht gesendet).' -ForegroundColor Yellow
    Write-Host ''
    for ($index = 0; $index -lt $providers.Count; $index++) {
        $item = $providers[$index]
        Write-Host ("  [{0}] {1}  (ID {2})  Schlüssel: {3}  aktiviert: {4}  Endpunkt: {5}" -f
            ($index + 1), (ConvertTo-DistillScreenText $item.providerName), (ConvertTo-DistillScreenText $item.providerId),
            (Get-KeyStatusText $item),
            $(if ($item.isEnabled) { 'ja' } else { 'nein' }), (ConvertTo-DistillScreenText $item.baseUrl))
    }
    if ($providers.Count -eq 0) {
        Stop-DistillScript 'Die API kennt keinen KI-Anbieter. Starte die API neu; sie legt die Anbieter beim Start an.'
    }

    $picked = $providers[(Read-DistillNumber 'Welchen Anbieter willst du verwenden? Nummer' 1 $providers.Count) - 1]
    $chosenProviderId = $picked.providerId

    $updateBody = @{ isEnabled = $true }
    $secretFields = $null
    if ($picked.requiresApiKey) {
        $enterKey = $true
        if ($picked.hasApiKey) {
            $enterKey = Read-DistillYesNo 'Für diesen Anbieter ist schon ein Schlüssel gespeichert. Durch einen neuen ersetzen?' $false
        }
        if ($enterKey) {
            $secretFields = @{ apiKey = (Read-DistillSecret 'API-Schlüssel des Anbieters (die Eingabe bleibt unsichtbar)') }
        }
    }

    $null = Invoke-DistillStep -Method PUT -Path ('/api/llm/providers/' + [uri]::EscapeDataString($chosenProviderId)) `
        -Body $updateBody -SecretFields $secretFields -Messages $providerUpdateMessages
    $secretFields = $null
    Write-Host 'Anbieter aktiviert.' -ForegroundColor Green

    Write-Host ''
    Write-Host '--- Modell ---' -ForegroundColor Cyan
    $apiModelId = Read-DistillRequiredText 'Modell-ID beim Anbieter (genau so, wie der Anbieter sie nennt)' $maxModelIdLength
    $modelName = (Read-Host 'Anzeigename für dich (Enter = die Modell-ID)').Trim()
    if ($modelName -eq '') { $modelName = $apiModelId }
    if ($modelName.Length -gt $maxNameLength) { $modelName = $modelName.Substring(0, $maxNameLength) }

    $chosenModelId = ConvertTo-InternalModelId $chosenProviderId $apiModelId
    $chosenModelName = $modelName
    $models = Get-DistillList '/api/llm/models' $modelListMessages
    $existing = @($models | Where-Object { $_.modelId -ceq $chosenModelId }) | Select-Object -First 1
    if ($existing) {
        if ($existing.providerId -cne $chosenProviderId -or $existing.apiModelId -cne $apiModelId) {
            Stop-DistillScript 'Unter dieser internen Modell-ID ist schon ein anderes Modell eingetragen. Wähle eine andere Modell-ID beim Anbieter und starte das Skript noch einmal.'
        }
        Write-Host 'Dieses Modell ist schon eingetragen; ich verwende es weiter.' -ForegroundColor Green
        $chosenModelName = $existing.modelName
    }
    else {
        $add = Invoke-DistillStep -Method POST -Path '/api/llm/models' -Messages $modelAddMessages -Tolerate 409 -Body @{
            modelId = $chosenModelId; modelName = $modelName; apiModelId = $apiModelId; providerId = $chosenProviderId }
        if ($add.StatusCode -eq 409) {
            Write-Host 'Dieses Modell ist schon eingetragen; ich verwende es weiter.' -ForegroundColor Green
        }
        else {
            Write-Host 'Modell angelegt.' -ForegroundColor Green
        }
    }

    $null = Invoke-DistillStep -Method PUT -Path ('/api/llm/models/' + [uri]::EscapeDataString($chosenModelId) + '/default') -Messages $modelDefaultMessages
    Write-Host 'Das Modell ist jetzt das Standardmodell.' -ForegroundColor Green
}

# ---------------------------------------------------------------- Mailbox

Write-Host ''
Write-Host '--- Postfach ---' -ForegroundColor Cyan
$accounts = Get-DistillList '/api/source-accounts'
$createAccount = $true
if ($accounts.Count -gt 0) {
    Write-Host 'Es ist schon ein Postfach eingerichtet:'
    foreach ($account in $accounts) {
        Write-Host ("  - {0}  ({1}, Benutzer {2}, Ordner {3}, aktiviert: {4}, letzter Abruf: {5})" -f
            (ConvertTo-DistillScreenText $account.displayName), (ConvertTo-DistillScreenText $account.host),
            (ConvertTo-DistillScreenText $account.userName), (ConvertTo-DistillScreenText $account.folder),
            $(if ($account.isEnabled) { 'ja' } else { 'nein' }), (ConvertTo-DistillLocalTime $account.lastSyncUtc))
    }
    $createAccount = Read-DistillYesNo 'Noch ein weiteres Postfach anlegen? (Nein = das vorhandene behalten)' $false
    if ($createAccount) {
        Write-Host 'Hinweis: Ein bestehendes Postfach lässt sich über die API weder ändern noch löschen; ein weiteres wird zusätzlich gelesen.' -ForegroundColor Yellow
    }
}

if ($createAccount) {
    Write-Host 'Distill liest das Postfach nur lesend und nur den Ordner INBOX. Bei vielen Anbietern brauchst du dafür ein eigenes App-Passwort statt deines normalen Passworts.'
    $displayName = Read-DistillRequiredText 'Anzeigename des Postfachs (nur für dich)' $maxNameLength
    $imapHost = Read-DistillRequiredText 'IMAP-Server (nur der Rechnername, ohne imap:// und ohne Pfad)' $maxHostLength
    while ($imapHost -match '[/\s:]') {
        Write-Host 'Bitte nur den Rechnernamen eingeben, ohne Schrägstriche, Leerzeichen oder Doppelpunkt.' -ForegroundColor Yellow
        $imapHost = Read-DistillRequiredText 'IMAP-Server' $maxHostLength
    }
    $useSsl = Read-DistillYesNo 'Verschlüsselte Verbindung von Anfang an (SSL/TLS)? Bei Nein wird STARTTLS verwendet' $true
    $suggestedPort = if ($useSsl) { $defaultImapSslPort } else { $defaultImapStartTlsPort }
    $port = Read-DistillNumber 'Port' $minPort $maxPort $suggestedPort
    $userName = Read-DistillRequiredText 'Benutzername für das Postfach' $maxNameLength
    $password = Read-DistillSecret 'Passwort des Postfachs (die Eingabe bleibt unsichtbar)'

    $null = Invoke-DistillStep -Method POST -Path '/api/source-accounts' -Messages $accountCreateMessages -Body @{
        displayName = $displayName; host = $imapHost; port = $port; useSsl = $useSsl; userName = $userName } `
        -SecretFields @{ password = $password }
    $password = $null
    Write-Host 'Postfach angelegt.' -ForegroundColor Green
}

# ---------------------------------------------------------------- Summary

Write-Host ''
Write-Host '=== Eingerichtet ===' -ForegroundColor Cyan
$providers = Get-DistillList '/api/llm/providers'
$models = Get-DistillList '/api/llm/models' $modelListMessages
$accounts = Get-DistillList '/api/source-accounts'
$defaultModel = @($models | Where-Object { $_.isDefault }) | Select-Object -First 1
if ($defaultModel) {
    Write-Host ("KI-Anbieter (ID):   {0}" -f (ConvertTo-DistillScreenText $defaultModel.providerId))
    Write-Host ("Standardmodell:     {0}  (Modell-ID {1}, beim Anbieter: {2})" -f
        (ConvertTo-DistillScreenText $defaultModel.modelName), (ConvertTo-DistillScreenText $defaultModel.modelId), (ConvertTo-DistillScreenText $defaultModel.apiModelId))
}
else {
    Write-Host 'Standardmodell:     keines (Der KI-Teil ist nicht eingerichtet.)' -ForegroundColor Yellow
}
foreach ($account in $accounts) {
    Write-Host ("Postfach:           {0}  (Server {1}, Benutzer {2})" -f
        (ConvertTo-DistillScreenText $account.displayName), (ConvertTo-DistillScreenText $account.host), (ConvertTo-DistillScreenText $account.userName))
}
if ($accounts.Count -eq 0) {
    Write-Host 'Postfach:           keines' -ForegroundColor Yellow
}

Write-Host ''
if ($defaultModel -and $accounts.Count -gt 0) {
    Write-Host 'Als Nächstes den Lauf starten (im selben zweiten Fenster):' -ForegroundColor Green
    Write-Host ("  pwsh -File `"{0}`"" -f (Join-Path $PSScriptRoot 'smoke-run.ps1'))
}
else {
    Write-Host 'Noch nicht vollständig: Starte dieses Skript noch einmal und richte den fehlenden Teil ein.' -ForegroundColor Yellow
}
