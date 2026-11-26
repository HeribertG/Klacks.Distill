# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Interactive and repeatable setup for the first supervised run, run by the owner while the API runs: picks the LLM provider
# (key, enable), adds a model and makes it the default, and creates one or several IMAP mailbox accounts. A new mailbox starts with
# the e-mail address; the IMAP server is proposed from DNS records of the address domain (MX, SRV) and a plain TCP connect to port 993
# (nothing is sent), and the address is proposed as the user name. Every new mailbox is
# tested right away (a failed test offers to delete it and enter the data again); existing mailboxes can be tested and deleted
# here too. Secrets are read as SecureString, sent once in a request body and never printed or stored by this script.
#
# Calls: GET /api/llm/providers, PUT /api/llm/providers/{id}, GET /api/llm/models, POST /api/llm/models,
#        PUT /api/llm/models/{id}/default, GET /api/source-accounts, POST /api/source-accounts,
#        POST /api/source-accounts/{id}/test, DELETE /api/source-accounts/{id}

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
$imapHostForbiddenCharacters = '[@/\\\s:]'
$emailPattern = '^[^@\s/\\:]+@(?<domain>[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?)+)$'
$imapTlsPort = 993
$imapProbeTimeoutMilliseconds = 3000
$imapMaxMxCandidates = 3
$imapHostLabelPrefix = 'imap'
$imapAlternativeLabelPrefix = 'mail'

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

$connectionTestTimeoutSeconds = 60
$accountTestMessages = @{
    404 = 'Die API kennt dieses Postfach nicht.'
    timeout = 'Der Verbindungstest hat nicht rechtzeitig geantwortet.'
}
$accountDeleteMessages = @{
    404 = 'Die API kennt dieses Postfach nicht (mehr).'
}

function Get-ConnectionResultText {
    param($Result)
    switch ([string]$Result.kind) {
        'Connected' {
            $count = if ($null -ne $Result.messageCount) { " Im Ordner INBOX liegen $($Result.messageCount) Nachrichten." } else { '' }
            return "Verbindung hergestellt: Die Anmeldung hat geklappt und der Ordner INBOX liess sich nur lesend öffnen.$count"
        }
        'AuthenticationFailed' { return 'Die Anmeldung wurde abgelehnt. Prüfe Benutzername und Passwort. Bei vielen Anbietern brauchst du ein eigenes App-Passwort statt deines normalen Passworts.' }
        'ServerUnreachable' { return 'Der Server ist nicht erreichbar. Prüfe den Servernamen, den Port und deine Internetverbindung.' }
        'TlsFailed' { return 'Die verschlüsselte Verbindung kam nicht zustande. Prüfe, ob der Port zur gewählten Verschlüsselung passt (meist 993 für SSL/TLS und 143 für STARTTLS).' }
        'FolderNotFound' { return 'Der Ordner INBOX wurde auf dem Server nicht gefunden. Prüfe, ob das Postfach einen Eingangsordner mit diesem Namen hat.' }
        'Failed' { return 'Die Verbindung ist aus einem anderen Grund fehlgeschlagen. Vielleicht lässt sich das gespeicherte Passwort nach einem Wechsel des Schlüsselspeichers nicht mehr lesen; dann lege das Postfach neu an. Sonst steht der Fehlertyp im Fenster der API.' }
        default { return 'Der Verbindungstest hat eine Antwort geliefert, die dieses Skript nicht kennt. Vermutlich passen API und Skript nicht zusammen.' }
    }
}

function Test-Mailbox {
    param([Parameter(Mandatory)][string]$AccountId, [Parameter(Mandatory)][string]$DisplayName)
    Write-Host ("Teste die Verbindung zu «{0}» (das kann bis zu 20 Sekunden dauern) ..." -f (ConvertTo-DistillScreenText $DisplayName))
    $response = Invoke-DistillApi -Method POST -Path ('/api/source-accounts/' + [uri]::EscapeDataString($AccountId) + '/test') -TimeoutSeconds $connectionTestTimeoutSeconds
    if (-not $response.Success -or $null -eq $response.Data) {
        Write-Host (Get-DistillFailureText -Response $response -Messages $accountTestMessages) -ForegroundColor Red
        return $null
    }
    $color = if ($response.Data.ok) { 'Green' } else { 'Red' }
    Write-Host (Get-ConnectionResultText $response.Data) -ForegroundColor $color
    return $response.Data
}

function Remove-Mailbox {
    param([Parameter(Mandatory)][string]$AccountId)
    $null = Invoke-DistillStep -Method DELETE -Path ('/api/source-accounts/' + [uri]::EscapeDataString($AccountId)) -Messages $accountDeleteMessages
    Write-Host 'Postfach gelöscht (nur in Distill; auf dem Mailserver wurde nichts verändert).' -ForegroundColor Green
}

function Get-DistillDnsRecords {
    param([Parameter(Mandatory)][string]$Name, [Parameter(Mandatory)][string]$Type)
    try {
        if (-not (Get-Command Resolve-DnsName -ErrorAction SilentlyContinue)) { return @() }
        return @(Resolve-DnsName -Name $Name -Type $Type -DnsOnly -ErrorAction Stop | Where-Object { $_.Type -eq $Type })
    }
    catch {
        return @()
    }
}

function Test-ImapHostName {
    param([string]$HostName)
    return (-not [string]::IsNullOrWhiteSpace($HostName)) -and ($HostName.Length -le $maxHostLength) -and ($HostName -notmatch $imapHostForbiddenCharacters)
}

function ConvertTo-ImapFromMailHost {
    param([Parameter(Mandatory)][string]$MailHost)
    $labels = @($MailHost.Split('.'))
    if ($labels.Count -ge 3) { return (@($imapHostLabelPrefix) + $labels[1..($labels.Count - 1)]) -join '.' }
    return "$imapHostLabelPrefix.$MailHost"
}

function Get-ImapHostCandidates {
    param([Parameter(Mandatory)][string]$Domain, [object[]]$SrvRecords = @(), [object[]]$MxRecords = @())
    $candidates = [System.Collections.Generic.List[string]]::new()
    foreach ($record in @($SrvRecords | Sort-Object { [int]$_.Priority })) {
        $target = ([string]$record.NameTarget).TrimEnd('.')
        if ($target -ne '') { $candidates.Add($target) }
    }
    foreach ($record in @($MxRecords | Sort-Object { [int]$_.Preference } | Select-Object -First $imapMaxMxCandidates)) {
        $mailHost = ([string]$record.NameExchange).TrimEnd('.')
        if ($mailHost -ne '') { $candidates.Add((ConvertTo-ImapFromMailHost $mailHost)) }
    }
    $candidates.Add("$imapHostLabelPrefix.$Domain")
    $candidates.Add("$imapAlternativeLabelPrefix.$Domain")
    $seen = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    $unique = foreach ($candidate in $candidates) {
        if ((Test-ImapHostName $candidate) -and $seen.Add($candidate)) { $candidate }
    }
    return , @($unique)
}

function Test-TcpPortReachable {
    param([Parameter(Mandatory)][string]$HostName, [Parameter(Mandatory)][int]$Port)
    $client = [System.Net.Sockets.TcpClient]::new()
    try {
        $task = $client.ConnectAsync($HostName, $Port)
        if (-not $task.Wait($imapProbeTimeoutMilliseconds)) { return $false }
        return $client.Connected
    }
    catch {
        return $false
    }
    finally {
        $client.Dispose()
    }
}

function Find-ProposedImapHost {
    param([Parameter(Mandatory)][string]$Domain)
    Write-Host ("Damit ich dir den IMAP-Server vorschlagen kann, schlage ich den Teil nach dem @ ({0}) bei deinem DNS-Server nach (MX- und SRV-Eintrag); sonst wird nichts gesendet." -f $Domain)
    $srv = Get-DistillDnsRecords -Name "_imaps._tcp.$Domain" -Type 'SRV'
    $mx = Get-DistillDnsRecords -Name $Domain -Type 'MX'
    $candidates = Get-ImapHostCandidates -Domain $Domain -SrvRecords $srv -MxRecords $mx
    Write-Host ("Ich probiere kurz, ob Port {0} dieser Server antwortet (es wird nur eine Verbindung geöffnet und gleich wieder geschlossen, nichts gesendet) ..." -f $imapTlsPort)
    foreach ($candidate in $candidates) {
        if (Test-TcpPortReachable -HostName $candidate -Port $imapTlsPort) { return $candidate }
    }
    return $null
}

function Read-ImapHost {
    param([string]$Proposal)
    $hostFormatHint = 'Ein Servername sieht so aus: imap.beispiel.ch. Es sind nur Buchstaben, Ziffern, Punkte und Bindestriche erlaubt, ohne http://, ohne @, ohne Schrägstrich, ohne Leerzeichen und ohne Doppelpunkt.'
    while ($true) {
        if ($Proposal) {
            $answer = (Read-Host ("IMAP-Server (Enter = übernehmen: {0})" -f $Proposal)).Trim()
            if ($answer -eq '') { $answer = $Proposal }
        }
        else {
            $answer = (Read-Host 'IMAP-Server (nur der Rechnername)').Trim()
        }
        if (Test-ImapHostName $answer) { return $answer }
        Write-Host $hostFormatHint -ForegroundColor Yellow
    }
}

function Read-DistillEmailAddress {
    while ($true) {
        $answer = (Read-Host 'E-Mail-Adresse dieses Postfachs (zum Beispiel anna@beispiel.ch)').Trim()
        if ($answer.Length -le $maxNameLength -and $answer -match $emailPattern) { return $answer }
        Write-Host 'Das sieht nicht wie eine E-Mail-Adresse aus. Sie braucht ein @ und dahinter einen Domainnamen mit Punkt, zum Beispiel anna@beispiel.ch.' -ForegroundColor Yellow
    }
}

function Add-Mailbox {
    Write-Host 'Distill liest das Postfach nur lesend und nur den Ordner INBOX. Bei vielen Anbietern brauchst du dafür ein eigenes App-Passwort statt deines normalen Passworts.'
    while ($true) {
        $displayName = Read-DistillRequiredText 'Anzeigename des Postfachs (nur für dich, zum Beispiel "Privat" oder "Firma")' $maxNameLength
        $emailAddress = Read-DistillEmailAddress
        $null = $emailAddress -match $emailPattern
        $proposedHost = Find-ProposedImapHost -Domain $Matches['domain']
        if ($proposedHost) {
            Write-Host ("Vorschlag: {0} (antwortet auf Port {1})." -f $proposedHost, $imapTlsPort) -ForegroundColor Green
        }
        else {
            Write-Host 'Ich habe keinen erreichbaren Server gefunden. Du kannst den Servernamen selbst eingeben (steht meist in der Hilfe deines Mail-Anbieters).' -ForegroundColor Yellow
        }
        $imapHost = Read-ImapHost -Proposal $proposedHost
        $useSsl = Read-DistillYesNo 'Verschlüsselte Verbindung von Anfang an (SSL/TLS)? Bei Nein wird STARTTLS verwendet' $true
        $suggestedPort = if ($useSsl) { $defaultImapSslPort } else { $defaultImapStartTlsPort }
        $port = Read-DistillNumber 'Port' $minPort $maxPort $suggestedPort
        $userName = (Read-Host ("Benutzername für das Postfach (Enter = übernehmen: {0})" -f $emailAddress)).Trim()
        if ($userName -eq '') { $userName = $emailAddress }
        while ($userName.Length -gt $maxNameLength) {
            $userName = Read-DistillRequiredText 'Benutzername für das Postfach' $maxNameLength
        }
        $password = Read-DistillSecret 'Passwort des Postfachs (die Eingabe bleibt unsichtbar)'

        $created = Invoke-DistillStep -Method POST -Path '/api/source-accounts' -Messages $accountCreateMessages -Body @{
            displayName = $displayName; host = $imapHost; port = $port; useSsl = $useSsl; userName = $userName } `
            -SecretFields @{ password = $password }
        $password.Dispose()
        $password = $null
        Write-Host 'Postfach angelegt.' -ForegroundColor Green

        $accountId = [string]$created.Data
        $result = Test-Mailbox -AccountId $accountId -DisplayName $displayName
        if ($result -and $result.ok) { return }

        if (-not (Read-DistillYesNo 'Der Test ist fehlgeschlagen. Dieses Postfach löschen und die Angaben noch einmal eingeben?' $true)) {
            Write-Host 'Das Postfach bleibt eingerichtet, obwohl der Test fehlgeschlagen ist. Du kannst es später in diesem Skript erneut testen oder löschen.' -ForegroundColor Yellow
            return
        }
        Remove-Mailbox -AccountId $accountId
    }
}

function Show-MailboxList {
    param($Accounts)
    for ($index = 0; $index -lt $Accounts.Count; $index++) {
        $account = $Accounts[$index]
        Write-Host ("  [{0}] {1}  (Server {2}, Benutzer {3}, Ordner {4}, letzter Abruf: {5})" -f
            ($index + 1), (ConvertTo-DistillScreenText $account.displayName), (ConvertTo-DistillScreenText $account.host),
            (ConvertTo-DistillScreenText $account.userName), (ConvertTo-DistillScreenText $account.folder), (ConvertTo-DistillLocalTime $account.lastSyncUtc))
    }
}

function Edit-ExistingMailboxes {
    while ($true) {
        $accounts = Get-DistillList '/api/source-accounts'
        if ($accounts.Count -eq 0) { return }
        Write-Host 'Eingerichtete Postfächer:'
        Show-MailboxList $accounts
        if (-not (Read-DistillYesNo 'Ein vorhandenes Postfach testen oder löschen?' $false)) { return }
        $picked = $accounts[(Read-DistillNumber 'Nummer des Postfachs' 1 $accounts.Count) - 1]
        $action = ''
        while ($action -notin 't', 'l') {
            $action = (Read-Host 'Testen (t) oder löschen (l)?').Trim().ToLowerInvariant()
        }
        if ($action -eq 't') {
            $null = Test-Mailbox -AccountId ([string]$picked.id) -DisplayName $picked.displayName
        }
        elseif (Read-DistillYesNo ("«{0}» mit allen dazugehörigen Notizen aus Distill löschen? Auf dem Mailserver ändert sich nichts." -f (ConvertTo-DistillScreenText $picked.displayName)) $false) {
            Remove-Mailbox -AccountId ([string]$picked.id)
        }
    }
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
    Write-Host 'Wichtig: Der Anbieter, den du jetzt wählst, erhält Absender, Betreff und Text der Mails, die Distill zusammenfasst (von als Massenmail erkannten Mails wie Newsletter gehen nur Absender und Betreff zu einer kurzen Vorprüfung, nie der Text, ausser die Vorprüfung hält die Mail für wichtig).' -ForegroundColor Yellow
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

# ---------------------------------------------------------------- Mailboxes

Write-Host ''
Write-Host '--- Postfächer ---' -ForegroundColor Cyan
Edit-ExistingMailboxes
while ($true) {
    $accounts = Get-DistillList '/api/source-accounts'
    if ($accounts.Count -eq 0) {
        $addMore = Read-DistillYesNo 'Es ist noch kein Postfach eingerichtet. Jetzt eines hinzufügen?' $true
    }
    else {
        $addMore = Read-DistillYesNo 'Weiteres Postfach hinzufügen?' $false
    }
    if (-not $addMore) { break }
    Add-Mailbox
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

$failedTests = 0
foreach ($account in $accounts) {
    Write-Host ("Postfach:           {0}  (Server {1}, Benutzer {2})" -f
        (ConvertTo-DistillScreenText $account.displayName), (ConvertTo-DistillScreenText $account.host), (ConvertTo-DistillScreenText $account.userName))
    $result = Test-Mailbox -AccountId ([string]$account.id) -DisplayName $account.displayName
    if (-not ($result -and $result.ok)) { $failedTests++ }
}
if ($accounts.Count -eq 0) {
    Write-Host 'Postfach:           keines' -ForegroundColor Yellow
}

Write-Host ''
if ($failedTests -gt 0) {
    Write-Host ("Achtung: Beim Verbindungstest sind {0} von {1} Postfächern durchgefallen. Der Lauf würde dort einen Fehler melden. Starte dieses Skript noch einmal, um sie zu testen oder zu löschen." -f $failedTests, $accounts.Count) -ForegroundColor Yellow
}
if ($defaultModel -and $accounts.Count -gt 0) {
    Write-Host 'Als Nächstes den Lauf starten (im selben zweiten Fenster):' -ForegroundColor Green
    Write-Host ("  pwsh -File `"{0}`"" -f (Join-Path $PSScriptRoot 'smoke-run.ps1'))
}
else {
    Write-Host 'Noch nicht vollständig: Starte dieses Skript noch einmal und richte den fehlenden Teil ein.' -ForegroundColor Yellow
}