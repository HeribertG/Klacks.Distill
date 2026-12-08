# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# The supervised first run, started by the owner: asks for confirmation, triggers exactly ONE manual pipeline pass, then shows
# the counters, the sync state of the mailboxes, the notes and the failed messages on screen. Writes nothing to disk. The last
# lines are a summary without mail content that is safe to share.
#
# A Microsoft mailbox that needs a new sign-in (flag or last error type SignInRequired) is announced before the run and skipped by it;
# the error types of a pass have a plain German hint each.
#
# Calls: GET /api/session, POST /api/session/login, GET /api/llm/providers, GET /api/llm/models, GET /api/source-accounts,
#        GET /api/notes, GET /api/messages/failed, GET /api/messages/bulk, POST /api/pipeline/run

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillApi.ps1')

# Mirrors the API: ImapDefaults.MaxMessagesPerPass / InitialBackfillDays, ListPaging.MaxPageSize,
# BulkCheckDefaults.MaxCheckTries / RecheckLimitPerAccount, PipelineDefaults.MaxMessageAttempts.
$maxMessagesPerAccount = 50
$backfillDays = 7
$maxCheckTries = 3
$recheckPerAccount = 10
$maxAttempts = 3
$listLimit = 100
$kindNames = @{ Request = 'Anfrage'; Reply = 'Antwort'; Notification = 'Meldung' }
$kindOrder = @('Request', 'Reply', 'Notification')
$runTimeoutSeconds = 3600
$importanceLevels = 1..5
$highImportanceFrom = 4
$senderWidth = 30
$topicWidth = 60
$subjectWidth = 50
$accountWidth = 20

$runMessages = @{
    409     = 'Es läuft schon ein Lauf (zum Beispiel ein früher gestarteter oder der automatische Abruf). Warte, bis er fertig ist, und starte dieses Skript dann noch einmal.'
    500     = 'Der Lauf ist in der API mit einem internen Fehler abgebrochen. Schau im Fenster der API nach dem Fehlertyp. Was schon fertig war, bleibt gespeichert.'
    timeout = "Nach $($runTimeoutSeconds / 60) Minuten kam keine Antwort. Die Anfrage wurde abgebrochen und damit auch der Lauf in der API. Fertige Notizen bleiben gespeichert; schon verarbeitete Mails werden beim nächsten Lauf nicht noch einmal an den Anbieter gesendet."
}

$counterExplanations = @(
    @('fetched', 'Gelesen', 'So viele Mails hat Distill in diesem Lauf (nur lesend) vom Postfach geholt, auch schon früher verarbeitete.'),
    @('distilled', 'Zusammengefasst', 'Aus so vielen neu gelesenen Mails ist eine Notiz entstanden (nachgeprüfte Massenmails zählen unter "Nachgeprüft, wichtig").'),
    @('bulk', 'Massenmails', 'Als Newsletter, Mailingliste oder Automatik-Antwort erkannt und abgelegt (geprüft oder ungeprüft, siehe die zwei Zeilen darunter): keine Notiz, der Text ging nie an den Anbieter.'),
    @('bulkPromoted', 'Massen, wichtig', 'Als Massenmail erkannt, aber die Vorprüfung (sie sieht nur Absender und Betreff) hielt sie für wichtig: Sie wurden wie normale Mails zusammengefasst und stehen als Notiz in der Liste.'),
    @('bulkUnchecked', 'Massen, ungeprüft', 'Als Massenmail abgelegt, ohne dass die Vorprüfung sie ansehen konnte (kein Modell, Tageslimit, Anbieter gestört oder keine brauchbare Antwort). Der Text ging nie an den Anbieter. Ein späterer Lauf prüft sie nach.'),
    @('bulkRechecked', 'Massen, nachgeprüft', "Früher ungeprüft abgelegte Massenmails, die diesmal nachträglich vorgeprüft wurden, wieder nur mit Absender und Betreff. Höchstens $recheckPerAccount je Postfach und Lauf, die neuesten zuerst."),
    @('bulkRecheckPromoted', 'Nachgeprüft, wichtig', 'So viele nachgeprüfte Massenmails, die die Vorprüfung für wichtig hielt, hat Distill in diesem Lauf noch einmal nur lesend aus dem Postfach geholt und zusammengefasst. Mitgezählt sind auch solche, die schon in einem früheren Lauf für wichtig gehalten wurden und gewartet haben (sie werden nicht noch einmal vorgeprüft). Sie stehen jetzt als Notiz in der Liste.'),
    @('bulkRecheckGivenUp', 'Massen, aufgegeben', "Für so viele Massenmails gab die Vorprüfung auch beim $maxCheckTries. Versuch keine brauchbare Antwort. Sie bleiben abgelegt und werden nicht mehr geprüft (Geprüft = ja)."),
    @('bulkRecheckGone', 'Massen, verschwunden', 'So viele abgelegte Massenmails liegen nicht mehr im Postfach (gelöscht, verschoben oder der Ordner wurde neu aufgebaut). Sie bleiben abgelegt und werden nicht mehr geprüft (Geprüft = ja).'),
    @('failed', 'Aufgegeben', 'Nach mehreren erfolglosen Versuchen endgültig aufgegeben (Liste weiter unten).'),
    @('deferred', 'Zurückgestellt', 'Der Versuch ist diesmal gescheitert; die Mail wird beim nächsten Lauf noch einmal versucht.'),
    @('skippedForBudget', 'Tageslimit', 'Wegen des täglichen Token-Budgets übersprungen; diese Mails warten auf den nächsten Tag.'),
    @('skippedNoLlm', 'Ohne Modell', 'Es gab kein nutzbares Standardmodell; die Mails warten, ohne einen Versuch zu verbrauchen.'),
    @('llmUnavailable', 'KI-Anbieter gestört', 'Der Anbieter meldete einen Fehler oder war nicht erreichbar; diese Mails warten, ohne einen Versuch zu verbrauchen.')
)

$errorHints = @{
    AuthenticationException     = 'Meist: Anmeldung am Postfach fehlgeschlagen (Benutzername, Passwort oder App-Passwort prüfen).'
    SocketException             = 'Meist: Der Server war nicht erreichbar (Servername und Port prüfen).'
    SslHandshakeException       = 'Meist: Die verschlüsselte Verbindung kam nicht zustande (SSL-Einstellung und Port prüfen).'
    CryptographicException      = 'Meist: Das gespeicherte Passwort lässt sich nicht entschlüsseln (Schlüsselspeicher geändert?). Lege das Postfach neu an.'
    OperationCanceledException  = 'Der Abruf wurde abgebrochen.'
    MailboxLoginRejectedException = 'Der Mailserver hat die Anmeldung abgelehnt: Ist IMAP für das Postfach eingeschaltet? Gehört die Adresse zum angemeldeten Microsoft-Konto?'
    SignInRequired              = 'Für dieses Microsoft-Postfach ist eine neue Anmeldung nötig (Microsoft nimmt die gespeicherte Anmeldung nicht mehr an, oder sie lässt sich nicht mehr lesen); das Postfach wurde übersprungen. Starte smoke-setup.ps1, wähle das Postfach und dann «a» (neu bei Microsoft anmelden). Notizen und Lesestand bleiben erhalten.'
    MicrosoftSignInNotConfigured = 'Die Microsoft-Anmeldung ist in Distill nicht eingerichtet (es fehlt die Anwendungs-ID); das Postfach wurde übersprungen. Anleitung: docs\microsoft-app-registration.md. Danach start-distill.ps1 mit dem Schalter -MicrosoftEinrichten noch einmal starten; es fragt dich dann nach der ID.'
    MicrosoftSignInAppRejected  = 'Microsoft hat die Anwendungs-ID abgelehnt, mit der Distill die gespeicherte Anmeldung erneuert; das Postfach wurde übersprungen. Die Anmeldung selbst bleibt gültig. Meist ist eine eigene Anwendungs-ID falsch: Prüfe sie im Browser unter Einstellungen › Konten › «Erweitert» oder nimm dort «Standard verwenden».'
    MicrosoftSignInUnreachable  = 'Der Anmeldedienst von Microsoft war nicht erreichbar oder hat gerade nicht geantwortet; das Postfach wurde übersprungen. Der nächste Lauf versucht es wieder; prüfe deine Internetverbindung.'
}

function Get-SenderText {
    param($Item)
    $name = ConvertTo-DistillScreenText $Item.senderName
    $text = if ($name -ne '') { $name } else { ConvertTo-DistillScreenText $Item.senderAddress }
    return ConvertTo-DistillScreenText $text $senderWidth
}

function ConvertTo-KindName {
    param($Value)
    $key = [string]$Value
    if ($kindNames.ContainsKey($key)) { return $kindNames[$key] }
    return ConvertTo-DistillScreenText $Value
}

function Get-ListCountText {
    param($Page)
    $shown = @($Page.Items).Count
    return $(if ($Page.TotalCount -gt $shown) { '{0} (angezeigt: die neuesten {1})' -f $Page.TotalCount, $shown } else { [string]$Page.TotalCount })
}

Write-Host ''
Write-Host '=== Distill: erster Probelauf ===' -ForegroundColor Cyan
Assert-DistillApiRunning
try {
Connect-DistillSession

$providers = Get-DistillList '/api/llm/providers'
$models = Get-DistillList '/api/llm/models'
$accounts = Get-DistillList '/api/source-accounts'
$notesBefore = Get-DistillPage '/api/notes?sort=Received&pageSize=100'
$failedBefore = Get-DistillPage '/api/messages/failed?pageSize=100'

$defaultModel = @($models | Where-Object { $_.isDefault }) | Select-Object -First 1
$defaultProvider = $null
if ($defaultModel) {
    $defaultProvider = @($providers | Where-Object { $_.providerId -eq $defaultModel.providerId }) | Select-Object -First 1
}
$providerReady = $defaultProvider -and $defaultModel.isEnabled -and $defaultProvider.isEnabled -and (-not $defaultProvider.requiresApiKey -or $defaultProvider.hasApiKey)
if (-not $providerReady) {
    Stop-DistillScript ('Es ist noch kein nutzbares Standardmodell eingerichtet. Führe zuerst aus:  pwsh -File "{0}"' -f (Join-Path $PSScriptRoot 'smoke-setup.ps1'))
}
$enabledAccounts = @($accounts | Where-Object { $_.isEnabled })
if ($enabledAccounts.Count -eq 0) {
    Stop-DistillScript ('Es ist noch kein aktives Postfach eingerichtet. Führe zuerst aus:  pwsh -File "{0}"' -f (Join-Path $PSScriptRoot 'smoke-setup.ps1'))
}
$needSignIn = @($enabledAccounts | Where-Object { Test-DistillSignInNeeded $_ })
if ($needSignIn.Count -gt 0) {
    Write-Host ''
    Write-Host ("Diese Microsoft-Postfächer brauchen eine neue Anmeldung und werden in diesem Lauf übersprungen: {0}. Neu anmelden: smoke-setup.ps1 starten, das Postfach wählen, dann «a»." -f
        (($needSignIn | ForEach-Object { '«' + (ConvertTo-DistillScreenText $_.displayName) + '»' }) -join ', ')) -ForegroundColor Yellow
    if ($needSignIn.Count -eq $enabledAccounts.Count) {
        Stop-DistillScript 'Kein einziges Postfach kann gelesen werden, weil alle eine neue Anmeldung brauchen. Melde sie zuerst neu an (smoke-setup.ps1) und starte diesen Lauf dann noch einmal.'
    }
}
$readableAccounts = @($enabledAccounts | Where-Object { -not (Test-DistillSignInNeeded $_) })

Write-Host ''
Write-Host 'Stand vorher:' -ForegroundColor Cyan
Write-Host ("  Notizen:               {0}" -f (Get-ListCountText $notesBefore))
Write-Host ("  Aufgegebene Mails:     {0}" -f (Get-ListCountText $failedBefore))

$neverRead = @($readableAccounts | Where-Object { $null -eq $_.lastSyncUtc })
$mailboxCountText = if ($readableAccounts.Count -eq 1) { '1 aktiviertes Postfach' } else { "$($readableAccounts.Count) aktivierte Postfächer" }
$window = if ($neverRead.Count -eq $readableAccounts.Count) {
    "der letzten $backfillDays Tage"
}
else {
    "(neue seit dem letzten Abruf; bei einem noch nie gelesenen Postfach aus den letzten $backfillDays Tagen)"
}
Write-Host ''
Write-Host ("Gleich werden {0} gelesen: " -f $mailboxCountText) -NoNewline -ForegroundColor Yellow
Write-Host (($readableAccounts | ForEach-Object { '«' + (ConvertTo-DistillScreenText $_.displayName) + '»' }) -join ', ')
Write-Host ("Aus jedem Postfach werden höchstens {0} Mails {1} nur lesend geholt, und alle, die nicht als Massenmail erkannt werden, gehen mit ihrem Text an den Anbieter {2} (Modell {3}). Von Massenmails gehen nur Absender und Betreff zur Vorprüfung, der Text nur dann, wenn sie wichtig scheinen." -f
    $maxMessagesPerAccount, $window, (ConvertTo-DistillScreenText $defaultProvider.providerName), (ConvertTo-DistillScreenText $defaultModel.modelName)) -ForegroundColor Yellow
Write-Host 'Das kann viele Minuten dauern. Mit Strg+C brichst du den Lauf ab; schon fertige Notizen bleiben gespeichert.'
if (-not (Read-DistillYesNo 'Jetzt einen Lauf starten?' $false)) {
    Write-Host 'Abgebrochen, es wurde nichts gelesen und nichts gesendet.'
    exit 0
}

Write-Host ''
Write-Host 'Der Lauf läuft. Jeder Punkt bedeutet: es arbeitet noch.' -ForegroundColor Cyan
$run = Invoke-DistillStep -Method POST -Path '/api/pipeline/run' -Messages $runMessages -TimeoutSeconds $runTimeoutSeconds -Heartbeat
$result = $run.Data
if ($null -eq $result) {
    Stop-DistillScript 'Die API hat den Lauf bestätigt, aber keine Zähler geliefert. Das passt vermutlich nicht zu diesem Skript.'
}

Write-Host ''
Write-Host '=== Ergebnis des Laufs ===' -ForegroundColor Cyan
foreach ($entry in $counterExplanations) {
    Write-Host ("  {0,-20}{1,5}   {2}" -f $entry[1], $result.($entry[0]), $entry[2])
}
if ($result.fetched -ge $maxMessagesPerAccount) {
    Write-Host ("Hinweis: Pro Postfach liest ein Lauf höchstens {0} Mails. Liegt in einem Postfach mehr, holt ein weiterer Lauf den Rest." -f $maxMessagesPerAccount) -ForegroundColor Yellow
}
if ($result.modelGateCause -eq 'UsageNotRecordable') {
    Write-Host 'Hinweis: Die Token-Nutzung ließ sich mehrmals nicht in der Datenbank speichern; Distill macht deshalb keine KI-Aufrufe mehr, die Mails warten. Sorge dafür, dass die Datenbank wieder schreibt (Speicherplatz, Rechte, Verbindung); der nächste Lauf prüft das selbst und macht dann weiter.' -ForegroundColor Yellow
}
elseif ($result.skippedNoLlm -gt 0 -or $result.llmUnavailable -gt 0) {
    Write-Host 'Hinweis: Mails warteten auf den KI-Anbieter. Prüfe Schlüssel, Modell-ID und Guthaben beim Anbieter, dann starte den Lauf noch einmal.' -ForegroundColor Yellow
}

$accountsAfter = Get-DistillList '/api/source-accounts'
$notesPage = Get-DistillPage '/api/notes?sort=Received&pageSize=100'
$failedPage = Get-DistillPage '/api/messages/failed?pageSize=100'
$bulkPage = Get-DistillPage '/api/messages/bulk?pageSize=100'
$notes = $notesPage.Items
$failed = $failedPage.Items
$bulk = $bulkPage.Items

Write-Host ''
Write-Host '=== Postfächer ===' -ForegroundColor Cyan
foreach ($account in $accountsAfter) {
    $errorType = if ($account.lastError) { ConvertTo-DistillScreenText $account.lastError } else { $null }
    Write-Host ("  {0}: letzter Abruf {1}, letzter Fehlertyp: {2}" -f
        (ConvertTo-DistillScreenText $account.displayName), (ConvertTo-DistillLocalTime $account.lastSyncUtc), $(if ($errorType) { $errorType } else { 'keiner' }))
    if ($errorType) {
        $hint = if ($errorHints.ContainsKey($errorType)) { $errorHints[$errorType] } else { 'Genaueres steht im Fenster der API.' }
        Write-Host "    $hint" -ForegroundColor Yellow
    }
}

Write-Host ''
Write-Host ("=== Notizen ({0}) ===" -f (Get-ListCountText $notesPage)) -ForegroundColor Cyan
if ($notes.Count -eq 0) {
    Write-Host '  Keine Notizen.'
}
else {
    $rows = foreach ($note in $notes) {
        [pscustomobject]@{
            Empfangen   = ConvertTo-DistillLocalTime $note.receivedUtc
            Art         = ConvertTo-KindName $note.kind
            Wichtigkeit = $note.importance
            Postfach    = ConvertTo-DistillScreenText $note.sourceAccountName $accountWidth
            Plattform   = ConvertTo-DistillPlatformName $note.platform
            Absender    = Get-SenderText $note
            Thema       = ConvertTo-DistillScreenText $note.topic $topicWidth
        }
    }
    $rows | Format-Table -AutoSize | Out-Host
    Write-Host 'Art (es gilt die erste passende Regel): 1. Anfrage = jemand will etwas von dir (auch automatisch, zum Beispiel "Bestätige deine Anmeldung"), auch wenn die Mail zugleich eine Antwort ist. 2. Antwort = jemand antwortet auf etwas, das du gesendet hast, und will nichts (zum Beispiel eine Absage oder ein Dank). 3. Meldung = alles andere. Anfragen und Antworten haben nie weniger als Wichtigkeit 3.'
    Write-Host 'Wichtigkeit: 5 = dringend und persönlich, heute handeln. 4 = persönlich, Antwort oder Entscheid nötig. 3 = persönlich, gut zu wissen. 2 = automatische Meldung mit etwas Relevanz. 1 = Werbung, Newsletter, Rauschen.'
    Write-Host ''
}

$important = @($notes | Where-Object { $_.importance -ge $highImportanceFrom })
Write-Host ("=== Wichtig (Stufe {0} und {1}): {2} ===" -f $highImportanceFrom, ($importanceLevels | Select-Object -Last 1), $important.Count) -ForegroundColor Cyan
foreach ($note in $important) {
    Write-Host ("[{0}] {1}: {2}  ({3}, {4}, Postfach {5})" -f $note.importance, (ConvertTo-KindName $note.kind), (ConvertTo-DistillScreenText $note.topic), (Get-SenderText $note), (ConvertTo-DistillLocalTime $note.receivedUtc), (ConvertTo-DistillScreenText $note.sourceAccountName)) -ForegroundColor White
    Write-Host ("    Kurz:            {0}" -f (ConvertTo-DistillScreenText $note.gist))
    Write-Host ("    Erwartete Aktion: {0}" -f $(if ($note.expectedAction) { ConvertTo-DistillScreenText $note.expectedAction } else { '-' }))
    $deadlineText = '-'
    if ($note.deadline) {
        $deadline = [datetime]::MinValue
        $deadlineText = if ([datetime]::TryParseExact([string]$note.deadline, 'yyyy-MM-dd', [cultureinfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::None, [ref]$deadline)) {
            $deadline.ToString('dd.MM.yyyy', [cultureinfo]::InvariantCulture)
        }
        else { ConvertTo-DistillScreenText $note.deadline }
    }
    Write-Host ("    Frist:           {0}" -f $deadlineText)
}

Write-Host ''
Write-Host ("=== Aufgegebene Mails ({0}) ===" -f (Get-ListCountText $failedPage)) -ForegroundColor Cyan
if ($failed.Count -eq 0) {
    Write-Host '  Keine.'
}
else {
    $failedRows = foreach ($item in $failed) {
        [pscustomobject]@{
            Empfangen = ConvertTo-DistillLocalTime $item.receivedUtc
            Postfach  = ConvertTo-DistillScreenText $item.sourceAccountName $accountWidth
            Plattform = ConvertTo-DistillPlatformName $item.platform
            Absender  = Get-SenderText $item
            Betreff   = ConvertTo-DistillScreenText $item.subject $subjectWidth
            Versuche  = $item.attempts
        }
    }
    $failedRows | Format-Table -AutoSize | Out-Host
}

Write-Host ''
Write-Host ("=== Als Massenmail abgelegt ({0}) ===" -f (Get-ListCountText $bulkPage)) -ForegroundColor Cyan
if ($bulk.Count -eq 0) {
    Write-Host '  Keine.'
}
else {
    $bulkRows = foreach ($item in $bulk) {
        [pscustomobject]@{
            Empfangen = ConvertTo-DistillLocalTime $item.receivedUtc
            Postfach  = ConvertTo-DistillScreenText $item.sourceAccountName $accountWidth
            Absender  = Get-SenderText $item
            Betreff   = ConvertTo-DistillScreenText $item.subject $subjectWidth
            Geprüft   = $(if ($item.preChecked) { 'ja' } elseif ($item.PSObject.Properties['promoted'] -and $item.promoted) { 'wichtig, wartet' } else { 'nein' })
        }
    }
    $bulkRows | Format-Table -AutoSize | Out-Host
    Write-Host ("Geprüft = ja: Die Mail ist erledigt und wird nicht mehr angesehen. Meist hat die Vorprüfung (nur Absender und Betreff) sie als unwichtig beurteilt; seltener gab die Vorprüfung auch nach {0} Versuchen keine brauchbare Antwort, oder die Mail lag nicht mehr im Postfach, als Distill sie nachholen wollte. Geprüft = nein: Es gab noch keine Vorprüfung (kein Modell, Tageslimit, Anbieter gestört oder keine brauchbare Antwort); die Mail wurde nur wegen ihrer Kopfzeilen als Massenmail abgelegt, und ein späterer Lauf prüft sie nach (höchstens {1} je Postfach und Lauf). Geprüft = wichtig, wartet: Die Vorprüfung hat die Mail schon für wichtig gehalten, aber sie ist noch nicht zusammengefasst (Tageslimit, Anbieter gestört, Postfach nicht erreichbar oder ein Versuch ist misslungen). Distill fragt die Vorprüfung nicht noch einmal, sondern holt die Mail in einem späteren Lauf wieder nur lesend und fasst sie zusammen; nach {2} misslungenen Versuchen steht sie unter den aufgegebenen Mails." -f $maxCheckTries, $recheckPerAccount, $maxAttempts)
}

$perLevel = foreach ($level in $importanceLevels) {
    '{0}={1}' -f $level, @($notes | Where-Object { $_.importance -eq $level }).Count
}
$perKind = foreach ($kind in $kindOrder) {
    '{0}={1}' -f $kindNames[$kind], @($notes | Where-Object { $_.kind -eq $kind }).Count
}
$bulkCheckedCount = @($bulk | Where-Object { $_.preChecked }).Count
$bulkWaitingCount = @($bulk | Where-Object { -not $_.preChecked -and $_.PSObject.Properties['promoted'] -and $_.promoted }).Count
$accountLines = foreach ($account in $accountsAfter) {
    $noteCount = @($notes | Where-Object { $_.sourceAccountId -eq $account.id }).Count
    $failedCount = @($failed | Where-Object { $_.sourceAccountId -eq $account.id }).Count
    '  Postfach «{0}»: Anmeldung={1} neueAnmeldungNötig={2} Notizen={3} aufgegeben={4} letzter Fehlertyp={5}' -f
        (ConvertTo-DistillScreenText $account.displayName), $(if (Test-DistillMicrosoftAccount $account) { 'Microsoft' } else { 'Passwort' }),
        $(if (Test-DistillSignInNeeded $account) { 'ja' } else { 'nein' }), $noteCount, $failedCount, $(if ($account.lastError) { ConvertTo-DistillScreenText $account.lastError } else { 'keiner' })
}

Write-Host ''
Write-Host '#####################################################################' -ForegroundColor Magenta
Write-Host 'ALLES OBERHALB DIESER ZEILE IST PRIVAT (Mail-Inhalte, Namen, Betreffs).' -ForegroundColor Magenta
Write-Host 'Nur der folgende Block darf an andere weitergegeben werden.' -ForegroundColor Magenta
Write-Host '#####################################################################' -ForegroundColor Magenta
Write-Host '=== ZUM WEITERGEBEN GEEIGNET (ohne Mail-Inhalt) ===' -ForegroundColor Green
Write-Host ('Zähler des Laufs: gelesen={0} zusammengefasst={1} massenmails={2} massenWichtig={3} massenUngeprüft={4} aufgegeben={5} zurückgestellt={6} tageslimit={7} ohneModell={8} anbieterGestört={9} massenNachgeprüft={10} nachgeprüftWichtig={11} massenAufgegeben={12} massenVerschwunden={13}' -f
    $result.fetched, $result.distilled, $result.bulk, $result.bulkPromoted, $result.bulkUnchecked, $result.failed, $result.deferred, $result.skippedForBudget, $result.skippedNoLlm, $result.llmUnavailable,
    $result.bulkRechecked, $result.bulkRecheckPromoted, $result.bulkRecheckGivenUp, $result.bulkRecheckGone)
Write-Host ("Notizen je Wichtigkeit (Stufe=Anzahl, höchstens die neuesten {0}): {1}" -f $listLimit, ($perLevel -join ' '))
Write-Host ("Notizen je Art (höchstens die neuesten {0}): {1}" -f $listLimit, ($perKind -join ' '))
Write-Host ("Als Massenmail abgelegt: {0}, davon erledigt (Geprüft = ja): {1}, davon wichtig und wartend: {2}" -f (Get-ListCountText $bulkPage), $bulkCheckedCount, $bulkWaitingCount)
if ($bulkPage.TotalCount -gt $bulk.Count) {
    Write-Host ("  (erledigt und wartend zählen nur unter den neuesten {0} der {1})" -f $bulk.Count, $bulkPage.TotalCount)
}
Write-Host ("Aufgegebene Mails: {0}" -f (Get-ListCountText $failedPage))
Write-Host ("Je Postfach (Anzeigename, nur Zahlen; Notizen und Aufgegebene aus den neuesten {0}):" -f $listLimit)
$accountLines | ForEach-Object { Write-Host $_ }
Write-Host '=== ENDE DES BLOCKS ===' -ForegroundColor Green
}
finally {
    Disconnect-DistillSession
}
