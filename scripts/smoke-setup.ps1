# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Interactive and repeatable setup for the first supervised run, run by the owner while the API runs: picks the LLM provider
# (key, enable), adds a model and makes it the default, and creates one or several mailbox accounts: IMAP with a password, or a
# Microsoft mailbox (Outlook.com, Hotmail, Live, Microsoft 365) by device code sign-in at Microsoft. A new mailbox starts with the
# e-mail address. For an address at a Microsoft consumer domain (outlook, hotmail, live, msn and their country variants: the
# pattern $microsoftConsumerDomainPattern, a proposal the user can decline) the script proposes the Microsoft sign-in; for every
# other address it asks explicitly whether the mailbox is a Microsoft 365 / Exchange Online mailbox, because a company address does
# not show it. For a password mailbox the IMAP server is proposed from DNS records of the address domain (MX, SRV) and a plain TCP
# connect to port 993 (nothing is sent), and the address is proposed as the user name. Every new mailbox is tested right away (a
# failed test offers to delete it and enter the data again); existing mailboxes can be tested, signed in again (Microsoft) and
# deleted here too. Secrets are read as SecureString, sent once in a request body and never printed or stored by this script. For
# a Microsoft mailbox the script shows only the user code and Microsoft's address and never sees a token; the user code is not
# written to any file. Ctrl+C while waiting leaves nothing broken: a pending sign-in simply expires in the API. On the first start it
# lets the owner set the Distill password (asked twice, never shown, never stored by the script).
#
# Calls: GET /api/session, POST /api/session/setup, POST /api/session/login,
#        GET /api/llm/providers, PUT /api/llm/providers/{id}, GET /api/llm/models, POST /api/llm/models,
#        PUT /api/llm/models/{id}/default, GET /api/source-accounts, POST /api/source-accounts,
#        POST /api/source-accounts/{id}/test, DELETE /api/source-accounts/{id}, POST /api/microsoft-sign-ins,
#        POST /api/microsoft-sign-ins/accounts/{id}, POST /api/microsoft-sign-ins/{signInId}/complete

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
$microsoftConsumerDomainPattern = '^(outlook|hotmail|live|msn)\.(com|[a-z]{2}|(co|com)\.[a-z]{2})$'
$microsoftImapHost = 'outlook.office365.com'
$microsoftMinPollSeconds = 1
$microsoftCompleteTimeoutSeconds = 90
$microsoftFallbackLifetimeSeconds = 900
$microsoftRecheckDelaySeconds = 3
$guidePath = Join-Path (Split-Path $PSScriptRoot -Parent) 'docs\microsoft-app-registration.md'
$microsoftStartTimeoutSeconds = 45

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
    422 = 'Für diesen Server und diesen Benutzernamen gibt es in Distill schon ein Postfach (Gross- und Kleinschreibung und Leerzeichen am Rand zählen nicht). Schau in der Liste der Postfächer nach. Das Postfach wurde nicht angelegt.'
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

$microsoftNotConfiguredText = "Die Microsoft-Anmeldung ist in Distill noch nicht eingerichtet. Dafür braucht Distill einmalig eine Anwendungs-ID, die du bei Microsoft anlegst (im Azure-Portal unter «App-Registrierungen»; dafür braucht dein Konto ein Verzeichnis, nicht zwingend ein Azure-Abonnement). Die Schritte stehen in $guidePath. Hast du die ID schon? Dann beende die API (Strg+C in ihrem Fenster) und starte start-distill.ps1 mit dem Schalter -MicrosoftEinrichten noch einmal; es fragt dich dann danach. Danach startest du dieses Skript noch einmal."
$microsoftTooManyText = 'Es laufen schon drei Microsoft-Anmeldungen, die noch nicht abgeschlossen sind. Warte höchstens 15 Minuten, bis sie ablaufen, und versuche es dann noch einmal.'
$microsoftUnavailableText = "Microsoft hat die Anmeldung nicht gestartet oder war nicht erreichbar. Prüfe deine Internetverbindung und die eingetragene Anwendungs-ID und versuche es später noch einmal. Ist die ID falsch eingetragen, beende die API (Strg+C in ihrem Fenster) und starte start-distill.ps1 mit dem Schalter -MicrosoftEinrichten; es fragt dich, ob es die gespeicherte ID ersetzen soll, und startet die API danach wieder."
$microsoftClientRejectedText = "Microsoft hat die Anwendung abgelehnt, mit der Distill sich anmeldet. Das ist kein vorübergehender Fehler: Entweder ist die eingetragene Anwendungs-ID falsch, oder die App-Registrierung bei Microsoft ist nicht richtig eingerichtet (zum Beispiel die unterstützten Kontotypen oder «Allow public client flows»). Es wurde nichts gespeichert. Prüfe die Registrierung nach der Anleitung in $guidePath. Ist die ID falsch, beende die API (Strg+C in ihrem Fenster) und starte start-distill.ps1 mit dem Schalter -MicrosoftEinrichten; es fragt dich, ob es die gespeicherte ID ersetzen soll."
$microsoftStartMessages = @{
    409 = $microsoftNotConfiguredText
    412 = $microsoftClientRejectedText
    400 = 'Die API hat die Angaben abgelehnt: Der Anzeigename oder die Mail-Adresse fehlt, ist zu lang (höchstens 200 Zeichen), oder die Adresse ist keine gültige Mail-Adresse. Es wurde nichts an Microsoft geschickt.'
    429 = $microsoftTooManyText
    502 = $microsoftUnavailableText
    timeout = 'Die API hat nicht rechtzeitig geantwortet. Es wurde noch nichts angelegt. Versuche es noch einmal.'
}
$microsoftRenewMessages = @{
    409 = $microsoftNotConfiguredText
    412 = $microsoftClientRejectedText
    404 = 'Die API kennt dieses Postfach nicht (mehr).'
    400 = 'Dieses Postfach meldet sich mit Passwort an, nicht über Microsoft. Lösche es und lege es als Microsoft-Postfach neu an, wenn du das willst.'
    429 = $microsoftTooManyText
    502 = $microsoftUnavailableText
    timeout = 'Die API hat nicht rechtzeitig geantwortet. Es wurde nichts geändert. Versuche es noch einmal.'
}
$microsoftCompleteMessages = @{
    409 = 'Du hast die Anmeldung auf der Microsoft-Seite abgelehnt. Es wurde nichts gespeichert.'
    410 = 'Der Code ist abgelaufen, bevor die Anmeldung fertig war. Es wurde nichts gespeichert.'
    412 = $microsoftClientRejectedText
    422 = 'Für diese Mail-Adresse gibt es inzwischen schon ein Postfach (vielleicht in einem anderen Fenster angelegt). Es wurde nichts zusätzlich gespeichert. Schau in der Liste der Postfächer nach.'
    424 = 'Die Anmeldung bei Microsoft hat geklappt, aber der Mailserver hat den Zugang abgelehnt. Es wurde nichts gespeichert und nichts geändert. Meist liegt es an einem von zwei Gründen: Du hast dich bei Microsoft mit einem anderen Konto angemeldet als dem, zu dem die Mail-Adresse gehört. Oder IMAP ist im Postfach ausgeschaltet. Bei einem Firmen- oder Schulkonto kann auch deine IT IMAP gesperrt haben.'
    502 = 'Microsoft hat die Anmeldung mit einem Fehler beendet. Es wurde nichts gespeichert. Falls die Microsoft-Seite einen Fehlertext oder einen Code (AADSTS...) angezeigt hat, notiere ihn; er hilft beim Suchen der Ursache.'
}
$microsoftImapReminder = 'Wichtig bei Outlook.com, Hotmail und Live: IMAP muss im Postfach erlaubt sein. Prüfe es: Outlook im Browser öffnen, dann Einstellungen, E-Mail, «Weiterleitung und IMAP» und dort «Geräte und Apps die Verwendung von IMAP gestatten» einschalten und speichern (englisch: Settings, Mail, Forwarding and IMAP, «Let devices and apps use IMAP»). Bei einem geprüften Konto war der Schalter schon an; ob das für jedes Konto gilt, ist nicht bekannt. Bei Microsoft 365 (Firmen- oder Schulkonto) entscheidet deine IT, ob IMAP erlaubt ist.'

function Get-ConnectionResultText {
    param($Result, [bool]$IsMicrosoft = $false)
    switch ([string]$Result.kind) {
        'Connected' {
            $count = if ($null -ne $Result.messageCount) { " Im Ordner INBOX liegen $($Result.messageCount) Nachrichten." } else { '' }
            return "Verbindung hergestellt: Die Anmeldung hat geklappt und der Ordner INBOX liess sich nur lesend öffnen.$count"
        }
        'AuthenticationFailed' {
            if ($IsMicrosoft) {
                return 'Der Mailserver hat die Anmeldung abgelehnt, obwohl Microsoft den Zugang erteilt hat. Ist IMAP für das Postfach eingeschaltet? Gehört die Mail-Adresse zum Microsoft-Konto, mit dem du dich angemeldet hast? Bei einem Firmen- oder Schulkonto kann deine IT IMAP gesperrt haben.'
            }
            return 'Die Anmeldung wurde abgelehnt. Prüfe Benutzername und Passwort. Bei vielen Anbietern brauchst du ein eigenes App-Passwort statt deines normalen Passworts.'
        }
        'ServerUnreachable' {
            if ($IsMicrosoft) { return "Der Mailserver von Microsoft ($microsoftImapHost) ist nicht erreichbar. Prüfe deine Internetverbindung und versuche es später noch einmal." }
            return 'Der Server ist nicht erreichbar. Prüfe den Servernamen, den Port und deine Internetverbindung.'
        }
        'TlsFailed' {
            if ($IsMicrosoft) { return 'Die verschlüsselte Verbindung zum Mailserver von Microsoft kam nicht zustande. Prüfe deine Internetverbindung und ob ein Sicherheitsprogramm oder ein Firmennetz die Verbindung stört.' }
            return 'Die verschlüsselte Verbindung kam nicht zustande. Prüfe, ob der Port zur gewählten Verschlüsselung passt (meist 993 für SSL/TLS und 143 für STARTTLS).'
        }
        'FolderNotFound' { return 'Der Ordner INBOX wurde auf dem Server nicht gefunden. Prüfe, ob das Postfach einen Eingangsordner mit diesem Namen hat.' }
        'Failed' {
            if ($IsMicrosoft) { return 'Die Verbindung ist aus einem anderen Grund fehlgeschlagen. Der Fehlertyp steht im Fenster der API.' }
            return 'Die Verbindung ist aus einem anderen Grund fehlgeschlagen. Vielleicht lässt sich das gespeicherte Passwort nach einem Wechsel des Schlüsselspeichers nicht mehr lesen; dann lege das Postfach neu an. Sonst steht der Fehlertyp im Fenster der API.'
        }
        'SignInRequired' { return 'Für dieses Postfach ist eine neue Anmeldung bei Microsoft nötig: Microsoft nimmt die gespeicherte Anmeldung nicht mehr an (zum Beispiel weil du den Zugriff in deinem Microsoft-Konto zurückgezogen hast oder sie abgelaufen ist), oder sie lässt sich nach einem Wechsel des Schlüsselspeichers nicht mehr lesen. Wähle in diesem Skript das Postfach und dann «a» (neu bei Microsoft anmelden). Notizen und Lesestand bleiben erhalten.' }
        'SignInNotConfigured' { return $microsoftNotConfiguredText }
        'SignInAppRejected' { return 'Microsoft hat die Anwendungs-ID abgelehnt, mit der Distill die gespeicherte Anmeldung erneuert. Die Anmeldung selbst bleibt gültig. Meist ist eine eigene Anwendungs-ID falsch: Prüfe sie im Browser unter Einstellungen › Konten › «Erweitert» oder nimm dort «Standard verwenden».' }
        'SignInServiceUnreachable' { return 'Der Anmeldedienst von Microsoft war nicht erreichbar. Prüfe deine Internetverbindung und versuche es später noch einmal. Die gespeicherte Anmeldung bleibt gültig.' }
        default { return 'Der Verbindungstest hat eine Antwort geliefert, die dieses Skript nicht kennt. Vermutlich passen API und Skript nicht zusammen.' }
    }
}

function Test-Mailbox {
    param([Parameter(Mandatory)][string]$AccountId, [Parameter(Mandatory)][string]$DisplayName, [bool]$IsMicrosoft = $false)
    Write-Host ("Teste die Verbindung zu «{0}» (das kann bis zu 20 Sekunden dauern) ..." -f (ConvertTo-DistillScreenText $DisplayName))
    $response = Invoke-DistillApi -Method POST -Path ('/api/source-accounts/' + [uri]::EscapeDataString($AccountId) + '/test') -TimeoutSeconds $connectionTestTimeoutSeconds
    if (-not $response.Success -or $null -eq $response.Data) {
        Write-Host (Get-DistillFailureText -Response $response -Messages $accountTestMessages) -ForegroundColor Red
        return $null
    }
    $color = if ($response.Data.ok) { 'Green' } else { 'Red' }
    Write-Host (Get-ConnectionResultText $response.Data $IsMicrosoft) -ForegroundColor $color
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

function Test-MicrosoftConsumerDomain {
    param([Parameter(Mandatory)][string]$Domain)
    return $Domain -match $microsoftConsumerDomainPattern
}

function New-SignInResult {
    param([Parameter(Mandatory)][string]$Outcome, $AccountId = $null, [bool]$MailboxVerified = $false)
    return [pscustomobject]@{ Outcome = $Outcome; AccountId = $AccountId; MailboxVerified = $MailboxVerified }
}

function Find-MicrosoftAccountByAddress {
    param($Accounts, [Parameter(Mandatory)][string]$Address)
    return @($Accounts | Where-Object { (Test-DistillMicrosoftAccount $_) -and ([string]$_.userName -ieq $Address) }) | Select-Object -First 1
}

function Resolve-InterruptedSignIn {
    param([Parameter(Mandatory)][string]$Address, [bool]$IsRenewal = $false, [string]$AccountId = '')
    Write-Host 'Ich prüfe jetzt in Distill nach, ob die Anmeldung trotzdem gespeichert wurde ...'
    Start-Sleep -Seconds $microsoftRecheckDelaySeconds
    $listing = Invoke-DistillApi -Method GET -Path '/api/source-accounts'
    if (-not $listing.Success) {
        Write-Host 'Distill antwortet nicht mehr. Ob die Anmeldung gespeichert wurde, weiss ich deshalb nicht. Starte die API in ihrem Fenster wieder (start-distill.ps1) und danach dieses Skript noch einmal: Die Liste der Postfächer zeigt dir, ob das Postfach angelegt ist.' -ForegroundColor Red
        return New-SignInResult 'Unknown'
    }
    $accounts = @($listing.Data)

    if ($IsRenewal) {
        $account = @($accounts | Where-Object { [string]$_.id -eq $AccountId }) | Select-Object -First 1
        if ($null -eq $account) {
            Write-Host 'Das Postfach gibt es in Distill nicht mehr.' -ForegroundColor Red
            return New-SignInResult 'NotSaved'
        }
        if (Test-DistillSignInNeeded $account) {
            Write-Host 'Das Postfach verlangt weiterhin eine neue Anmeldung. Die neue Anmeldung wurde also nicht gespeichert.' -ForegroundColor Red
            return New-SignInResult 'NotSaved'
        }
        Write-Host 'Das Postfach verlangt keine neue Anmeldung mehr. Ob die neue Anmeldung gespeichert wurde, kann ich nicht sicher sagen; der Test gleich zeigt es.' -ForegroundColor Yellow
        return New-SignInResult 'Unknown' $AccountId
    }

    $existing = Find-MicrosoftAccountByAddress -Accounts $accounts -Address $Address
    if ($existing) {
        Write-Host ("Das Postfach «{0}» ist in Distill angelegt." -f (ConvertTo-DistillScreenText $existing.displayName)) -ForegroundColor Green
        return New-SignInResult 'Saved' ([string]$existing.id)
    }
    Write-Host 'Es ist (noch) kein Postfach für diese Adresse angelegt. Falls es doch gleich auftaucht, siehst du es in der Liste der Postfächer. Meldet Distill beim nächsten Versuch, es gebe die Adresse schon, dann ist es angelegt, und du wählst dort «neu anmelden».' -ForegroundColor Yellow
    return New-SignInResult 'NotSaved'
}

function Wait-MicrosoftSignIn {
    param([Parameter(Mandatory)]$Started, [Parameter(Mandatory)][string]$Address, [bool]$IsRenewal = $false, [string]$AccountId = '')
    $signInId = [string]$Started.signInId
    $verificationUri = ConvertTo-DistillScreenText $Started.verificationUri
    $interval = [Math]::Max($microsoftMinPollSeconds, [int]$Started.intervalSeconds)
    $expires = [DateTimeOffset]::MinValue
    if (-not [DateTimeOffset]::TryParse([string]$Started.expiresUtc, [cultureinfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::AssumeUniversal, [ref]$expires)) {
        $expires = [DateTimeOffset]::UtcNow.AddSeconds($microsoftFallbackLifetimeSeconds)
    }

    Write-Host ''
    Write-Host '=== Jetzt bei Microsoft anmelden ===' -ForegroundColor Cyan
    Write-Host ("  1. Öffne diese Adresse in einem Browser:  {0}" -f $verificationUri)
    Write-Host '  2. Gib dort diesen Code ein:'
    Write-Host ''
    Write-Host ("         {0}" -f (ConvertTo-DistillScreenText $Started.userCode)) -ForegroundColor Yellow
    Write-Host ''
    Write-Host ("  3. Melde dich mit genau dem Microsoft-Konto dieses Postfachs an: {0}" -f (ConvertTo-DistillScreenText $Address))
    Write-Host '  4. Bestätige die Frage von Microsoft (die Anwendung darf auf das Postfach zugreifen).'
    Write-Host ''
    Write-Host ("Der Code ist kein Passwort und gilt nur bis {0}. Gib ihn nur auf der Microsoft-Seite ein. Danach musst du hier nichts tippen: Dieses Fenster fragt alle {1} Sekunden nach, ob du fertig bist. Sobald du bestätigt hast, prüft Distill noch kurz, ob das Postfach den Zugang annimmt (bis zu 20 Sekunden). Mit Strg+C brichst du ab." -f
        (ConvertTo-DistillLocalTime $Started.expiresUtc), $interval)

    $parsedUri = $null
    if ([uri]::TryCreate([string]$Started.verificationUri, [UriKind]::Absolute, [ref]$parsedUri) -and $parsedUri.Scheme -eq 'https') {
        if (Read-DistillYesNo 'Soll ich die Microsoft-Seite jetzt im Browser öffnen?' $true) {
            try {
                Start-Process $parsedUri.AbsoluteUri
            }
            catch {
                Write-Host 'Der Browser liess sich nicht öffnen. Öffne die Adresse oben bitte selbst.' -ForegroundColor Yellow
            }
        }
    }

    Write-Host 'Warte auf deine Anmeldung (jeder Punkt: noch nicht fertig) ' -NoNewline
    $result = $null
    try {
        while ($true) {
            Start-Sleep -Seconds $interval
            $response = Invoke-DistillApi -Method POST -Path ('/api/microsoft-sign-ins/' + [uri]::EscapeDataString($signInId) + '/complete') -TimeoutSeconds $microsoftCompleteTimeoutSeconds
            if ($response.Failure) {
                Write-Host ''
                Write-Host 'Die Antwort von Distill auf die Anmeldung ist ausgeblieben. Das Postfach kann trotzdem schon gespeichert sein.' -ForegroundColor Yellow
                $result = Resolve-InterruptedSignIn -Address $Address -IsRenewal $IsRenewal -AccountId $AccountId
                break
            }

            $code = $response.StatusCode
            if ($code -eq 202) {
                if ([DateTimeOffset]::UtcNow -ge $expires) {
                    Write-Host ''
                    Write-Host 'Der Code ist abgelaufen, bevor die Anmeldung fertig war. Es wurde nichts gespeichert.' -ForegroundColor Red
                    $result = New-SignInResult 'NotSaved'
                    break
                }
                Write-Host '.' -NoNewline
                continue
            }

            Write-Host ''
            if ($code -eq 200 -or $code -eq 201) {
                if ($null -eq $response.Data -or -not $response.Data.accountId) {
                    Write-Host 'Distill hat die Anmeldung bestätigt, aber keine Postfach-Nummer genannt.' -ForegroundColor Yellow
                    $result = Resolve-InterruptedSignIn -Address $Address -IsRenewal $IsRenewal -AccountId $AccountId
                    break
                }
                Write-Host 'Anmeldung bei Microsoft abgeschlossen und gespeichert.' -ForegroundColor Green
                $verified = [bool]$response.Data.mailboxVerified
                if ($verified) {
                    Write-Host 'Der Mailserver hat den Zugang geprüft und angenommen.' -ForegroundColor Green
                }
                else {
                    Write-Host 'Achtung: Distill konnte den Mailserver von Microsoft gerade nicht prüfen. Die Anmeldung ist trotzdem gespeichert. Der Verbindungstest gleich zeigt, ob der Zugang klappt; wenn nicht, wiederhole ihn später (Postfach wählen, dann «t»).' -ForegroundColor Yellow
                }
                $result = New-SignInResult 'Saved' ([string]$response.Data.accountId) $verified
                break
            }

            if ($code -eq 404) {
                Write-Host 'Distill kennt diese Anmeldung nicht (mehr). Das passiert, wenn die API zwischendurch neu gestartet wurde oder die Anmeldung schon beendet war.' -ForegroundColor Yellow
                $result = Resolve-InterruptedSignIn -Address $Address -IsRenewal $IsRenewal -AccountId $AccountId
                break
            }

            if ($microsoftCompleteMessages.ContainsKey($code)) {
                Write-Host $microsoftCompleteMessages[$code] -ForegroundColor Red
            }
            else {
                Write-Host (Get-DistillFailureText -Response $response) -ForegroundColor Red
                Write-Host 'Es wurde nichts gespeichert.' -ForegroundColor Red
            }
            $result = New-SignInResult 'NotSaved'
            break
        }
    }
    finally {
        if ($null -eq $result) {
            Write-Host ''
            Write-Host 'Unterbrochen (Strg+C oder ein Fehler). Die offene Anmeldung bei Microsoft verfällt von selbst, es ist nichts kaputt. Hattest du bei Microsoft schon bestätigt, kann das Postfach trotzdem angelegt worden sein; die Liste der Postfächer beim nächsten Start dieses Skripts zeigt es.' -ForegroundColor Yellow
        }
    }
    return $result
}

function Invoke-MicrosoftStart {
    param([Parameter(Mandatory)][string]$Path, [hashtable]$Body, [Parameter(Mandatory)][hashtable]$Messages)
    $response = Invoke-DistillApi -Method POST -Path $Path -Body $Body -TimeoutSeconds $microsoftStartTimeoutSeconds
    if ($response.Success -and $response.StatusCode -eq 200 -and $null -ne $response.Data) {
        return [pscustomobject]@{ Started = $response.Data; StatusCode = 200 }
    }
    if ($response.Failure -or $response.StatusCode -ne 422) {
        Write-Host (Get-DistillFailureText -Response $response -Messages $Messages) -ForegroundColor Red
    }
    return [pscustomobject]@{ Started = $null; StatusCode = $response.StatusCode }
}

function Update-MicrosoftSignIn {
    param([Parameter(Mandatory)]$Account)
    $accountId = [string]$Account.id
    $displayName = [string]$Account.displayName
    $address = [string]$Account.userName
    Write-Host $microsoftImapReminder -ForegroundColor Yellow
    while ($true) {
        $start = Invoke-MicrosoftStart -Path ('/api/microsoft-sign-ins/accounts/' + [uri]::EscapeDataString($accountId)) -Messages $microsoftRenewMessages
        if ($null -eq $start.Started) { return }

        $signIn = Wait-MicrosoftSignIn -Started $start.Started -Address $address -IsRenewal $true -AccountId $accountId
        if ($signIn.Outcome -eq 'NotSaved') {
            if (Read-DistillYesNo 'Die Anmeldung noch einmal starten?' $true) { continue }
            return
        }
        if ($signIn.Outcome -eq 'Unknown' -and $null -eq $signIn.AccountId) { return }

        if ($signIn.Outcome -eq 'Saved') {
            Write-Host 'Neu angemeldet. Das Postfach behält seine Notizen und seinen Lesestand.' -ForegroundColor Green
        }
        $null = Test-Mailbox -AccountId $accountId -DisplayName $displayName -IsMicrosoft $true
        return
    }
}

function Resolve-ExistingAddress {
    param([Parameter(Mandatory)][string]$Address)
    $listing = Invoke-DistillApi -Method GET -Path '/api/source-accounts'
    $existing = $null
    if ($listing.Success) {
        $existing = @(@($listing.Data) | Where-Object { [string]$_.userName -ieq $Address }) | Select-Object -First 1
    }
    if ($null -eq $existing) {
        Write-Host 'Für diese Mail-Adresse gibt es in Distill schon ein Postfach. Schau in der Liste der Postfächer nach.' -ForegroundColor Yellow
        return
    }
    $name = ConvertTo-DistillScreenText $existing.displayName
    if (-not (Test-DistillMicrosoftAccount $existing)) {
        Write-Host ("Für diese Mail-Adresse gibt es schon das Postfach «{0}», und es meldet sich mit einem Passwort an. Willst du stattdessen Microsoft verwenden, lösche es zuerst (Liste der Postfächer, dann «l») und lege es neu an." -f $name) -ForegroundColor Yellow
        return
    }
    Write-Host ("Für diese Mail-Adresse gibt es schon das Microsoft-Postfach «{0}»." -f $name) -ForegroundColor Yellow
    if (Read-DistillYesNo 'Dort neu bei Microsoft anmelden (Notizen und Lesestand bleiben erhalten)?' $true) {
        Update-MicrosoftSignIn -Account $existing
    }
}

function Add-MicrosoftMailbox {
    param([Parameter(Mandatory)][string]$DisplayName, [Parameter(Mandatory)][string]$Address)
    Write-Host 'Bei einem Microsoft-Postfach gibst du Distill kein Passwort: Du meldest dich auf einer Seite von Microsoft an und erlaubst den Zugriff. Microsoft beschränkt diesen Zugriff nicht aufs Lesen; Distill öffnet aber nur den Ordner INBOX und nur lesend und sendet nie.'
    Write-Host $microsoftImapReminder -ForegroundColor Yellow
    if (-not (Read-DistillYesNo 'Jetzt bei Microsoft anmelden? (Mit n kannst du zuerst IMAP einschalten.)' $true)) {
        Write-Host 'Dann schalte IMAP zuerst ein und wähle danach noch einmal «Weiteres Postfach hinzufügen».' -ForegroundColor Yellow
        return $true
    }

    while ($true) {
        $start = Invoke-MicrosoftStart -Path '/api/microsoft-sign-ins' -Messages $microsoftStartMessages -Body @{
            displayName = $DisplayName; mailboxAddress = $Address }
        if ($start.StatusCode -eq 422) {
            Resolve-ExistingAddress -Address $Address
            return $true
        }
        if ($null -eq $start.Started) { return $true }

        $signIn = Wait-MicrosoftSignIn -Started $start.Started -Address $Address
        if ($signIn.Outcome -eq 'NotSaved') {
            if (Read-DistillYesNo ('Die Anmeldung mit der Adresse {0} noch einmal starten?' -f (ConvertTo-DistillScreenText $Address)) $true) { continue }
            return $true
        }
        if ($null -eq $signIn.AccountId) { return $true }

        Write-Host 'Postfach angelegt.' -ForegroundColor Green
        $result = Test-Mailbox -AccountId $signIn.AccountId -DisplayName $DisplayName -IsMicrosoft $true
        if ($result -and $result.ok) { return $true }

        $deleteDefault = [bool]($result -and [string]$result.kind -eq 'AuthenticationFailed')
        if (-not (Read-DistillYesNo 'Der Test ist fehlgeschlagen. Dieses Postfach löschen und die Angaben noch einmal eingeben?' $deleteDefault)) {
            Write-Host 'Das Postfach bleibt eingerichtet, obwohl der Test fehlgeschlagen ist. Du kannst es später in diesem Skript erneut testen, neu anmelden oder löschen.' -ForegroundColor Yellow
            return $true
        }
        Remove-Mailbox -AccountId $signIn.AccountId
        return $false
    }
}

function Add-PasswordMailbox {
    param([Parameter(Mandatory)][string]$DisplayName, [Parameter(Mandatory)][string]$EmailAddress)
    Write-Host 'Bei vielen Anbietern brauchst du für Distill ein eigenes App-Passwort statt deines normalen Passworts.'
    $null = $EmailAddress -match $emailPattern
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
    $userName = (Read-Host ("Benutzername für das Postfach (Enter = übernehmen: {0})" -f $EmailAddress)).Trim()
    if ($userName -eq '') { $userName = $EmailAddress }
    while ($userName.Length -gt $maxNameLength) {
        $userName = Read-DistillRequiredText 'Benutzername für das Postfach' $maxNameLength
    }
    $password = Read-DistillSecret 'Passwort des Postfachs (die Eingabe bleibt unsichtbar)'

    $created = Invoke-DistillStep -Method POST -Path '/api/source-accounts' -Messages $accountCreateMessages -Body @{
        displayName = $DisplayName; host = $imapHost; port = $port; useSsl = $useSsl; userName = $userName } `
        -SecretFields @{ password = $password }
    $password.Dispose()
    $password = $null
    Write-Host 'Postfach angelegt.' -ForegroundColor Green

    $accountId = [string]$created.Data
    $result = Test-Mailbox -AccountId $accountId -DisplayName $DisplayName
    if ($result -and $result.ok) { return $true }

    if (-not (Read-DistillYesNo 'Der Test ist fehlgeschlagen. Dieses Postfach löschen und die Angaben noch einmal eingeben?' $true)) {
        Write-Host 'Das Postfach bleibt eingerichtet, obwohl der Test fehlgeschlagen ist. Du kannst es später in diesem Skript erneut testen oder löschen.' -ForegroundColor Yellow
        return $true
    }
    Remove-Mailbox -AccountId $accountId
    return $false
}

function Add-Mailbox {
    Write-Host 'Distill liest das Postfach nur lesend und nur den Ordner INBOX.'
    while ($true) {
        $displayName = Read-DistillRequiredText 'Anzeigename des Postfachs (nur für dich, zum Beispiel "Privat" oder "Firma")' $maxNameLength
        $emailAddress = Read-DistillEmailAddress
        $null = $emailAddress -match $emailPattern
        $domain = $Matches['domain']

        if (Test-MicrosoftConsumerDomain $domain) {
            Write-Host 'Die Adresse gehört vermutlich zu Microsoft (Outlook.com, Hotmail oder Live). Dafür meldest du dich bei Microsoft an; Distill bekommt dein Passwort nie.' -ForegroundColor Green
            $useMicrosoft = Read-DistillYesNo 'Mit Microsoft anmelden? (Bei Nein richtest du das Postfach mit einem Passwort ein.)' $true
        }
        else {
            $useMicrosoft = Read-DistillYesNo 'Liegt dieses Postfach bei Microsoft 365 / Exchange Online (Firmen- oder Schulkonto von Microsoft)? Man sieht es der Adresse nicht an; bist du unsicher, antworte mit n' $false
        }

        $finished = if ($useMicrosoft) { Add-MicrosoftMailbox -DisplayName $displayName -Address $emailAddress } else { Add-PasswordMailbox -DisplayName $displayName -EmailAddress $emailAddress }
        if ($finished) { return }
    }
}

function Get-MailboxKindText {
    param($Account)
    if (-not (Test-DistillMicrosoftAccount $Account)) { return 'Passwort' }
    return $(if (Test-DistillSignInNeeded $Account) { 'Microsoft, NEUE ANMELDUNG NÖTIG' } else { 'Microsoft' })
}

function Show-MailboxList {
    param($Accounts)
    for ($index = 0; $index -lt $Accounts.Count; $index++) {
        $account = $Accounts[$index]
        Write-Host ("  [{0}] {1}  ({2}; Server {3}, Benutzer {4}, Ordner {5}, letzter Abruf: {6})" -f
            ($index + 1), (ConvertTo-DistillScreenText $account.displayName), (Get-MailboxKindText $account),
            (ConvertTo-DistillScreenText $account.host), (ConvertTo-DistillScreenText $account.userName),
            (ConvertTo-DistillScreenText $account.folder), (ConvertTo-DistillLocalTime $account.lastSyncUtc))
    }
}

function Edit-ExistingMailboxes {
    while ($true) {
        $accounts = Get-DistillList '/api/source-accounts'
        if ($accounts.Count -eq 0) { return }
        Write-Host 'Eingerichtete Postfächer:'
        Show-MailboxList $accounts
        if (-not (Read-DistillYesNo 'Ein vorhandenes Postfach testen, neu anmelden oder löschen?' $false)) { return }
        $picked = $accounts[(Read-DistillNumber 'Nummer des Postfachs' 1 $accounts.Count) - 1]
        $isMicrosoft = Test-DistillMicrosoftAccount $picked
        $allowed = if ($isMicrosoft) { @('t', 'a', 'l') } else { @('t', 'l') }
        $question = if ($isMicrosoft) { 'Testen (t), neu bei Microsoft anmelden (a) oder löschen (l)?' } else { 'Testen (t) oder löschen (l)?' }
        $action = ''
        while ($action -notin $allowed) {
            $action = (Read-Host $question).Trim().ToLowerInvariant()
        }
        if ($action -eq 't') {
            $null = Test-Mailbox -AccountId ([string]$picked.id) -DisplayName $picked.displayName -IsMicrosoft $isMicrosoft
        }
        elseif ($action -eq 'a') {
            Update-MicrosoftSignIn -Account $picked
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
try {
Connect-DistillSession -AllowSetup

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
    Write-Host ("Postfach:           {0}  ({1}; Server {2}, Benutzer {3})" -f
        (ConvertTo-DistillScreenText $account.displayName), (Get-MailboxKindText $account),
        (ConvertTo-DistillScreenText $account.host), (ConvertTo-DistillScreenText $account.userName))
    $result = Test-Mailbox -AccountId ([string]$account.id) -DisplayName $account.displayName -IsMicrosoft (Test-DistillMicrosoftAccount $account)
    if (-not ($result -and $result.ok)) { $failedTests++ }
}
if ($accounts.Count -eq 0) {
    Write-Host 'Postfach:           keines' -ForegroundColor Yellow
}

Write-Host ''
if ($failedTests -gt 0) {
    Write-Host ("Achtung: Beim Verbindungstest sind {0} von {1} Postfächern durchgefallen. Der Lauf würde dort einen Fehler melden. Starte dieses Skript noch einmal, um sie zu testen, neu anzumelden oder zu löschen." -f $failedTests, $accounts.Count) -ForegroundColor Yellow
}
if ($defaultModel -and $accounts.Count -gt 0) {
    Write-Host 'Als Nächstes den Lauf starten (im selben zweiten Fenster):' -ForegroundColor Green
    Write-Host ("  pwsh -File `"{0}`"" -f (Join-Path $PSScriptRoot 'smoke-run.ps1'))
}
else {
    Write-Host 'Noch nicht vollständig: Starte dieses Skript noch einmal und richte den fehlenden Teil ein.' -ForegroundColor Yellow
}
}
finally {
    Disconnect-DistillSession
}
