# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Shared helpers of the three smoke-run scripts: the one place for the base address and the request guard header,
# one function for every HTTP call, and the prompts. Dot-source it; do not run it.
#
# Secret rule: a secret is only ever a SecureString. Invoke-DistillApi turns it into text for the single request body
# in memory and never prints, logs or stores it. A failed call yields only the status code and a fixed sentence,
# never the request body and never the response body.
#
# Session: every call except GET /api/session needs the owner session. The cookie lives only in $script:DistillCookies (memory of
# this PowerShell process) and is never written anywhere; the password is a SecureString, turned into text only for the one request
# body. Every script run is its own session on the server (one device in the list); the scripts end it with Disconnect-DistillSession
# in a finally block, so script runs never fill the limit of 10 active sessions and never push the browser out.

$script:DistillBaseUrl = 'http://127.0.0.1:5080'
$script:DistillGuardHeaderName = 'X-Distill-Request'
$script:DistillGuardHeaderValue = '1'
$script:DistillScriptsDir = $PSScriptRoot
$script:DistillHeartbeatMilliseconds = 5000
$script:DistillDefaultTimeoutSeconds = 30
$script:DistillControlCharacters = '[\p{Cc}\p{Cf}]'
$script:DistillMicrosoftAuthKind = 'MicrosoftOAuth'
$script:DistillSignInRequiredError = 'SignInRequired'
$script:DistillCookies = [System.Net.CookieContainer]::new()
$script:DistillSessionPath = '/api/session'
$script:DistillLoginAttempts = 3
$script:DistillSecondsPerMinute = 60

function Invoke-DistillApi {
    param(
        [Parameter(Mandatory)][ValidateSet('GET', 'POST', 'PUT', 'DELETE')][string]$Method,
        [Parameter(Mandatory)][string]$Path,
        [hashtable]$Body,
        [hashtable]$SecretFields,
        [int]$TimeoutSeconds = $script:DistillDefaultTimeoutSeconds,
        [switch]$Heartbeat
    )

    $outcome = [pscustomobject]@{ Success = $false; StatusCode = 0; Failure = $null; Data = $null; RetryAfterSeconds = 0 }

    $handler = [System.Net.Http.HttpClientHandler]::new()
    $handler.UseProxy = $false
    $handler.AllowAutoRedirect = $false
    $handler.CookieContainer = $script:DistillCookies
    $client = [System.Net.Http.HttpClient]::new($handler)
    $client.Timeout = [TimeSpan]::FromSeconds($TimeoutSeconds)
    $request = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::new($Method), "$($script:DistillBaseUrl)$Path")
    $null = $request.Headers.TryAddWithoutValidation($script:DistillGuardHeaderName, $script:DistillGuardHeaderValue)

    try {
        if ($Body -or $SecretFields) {
            $payload = @{}
            if ($Body) {
                foreach ($key in $Body.Keys) { $payload[$key] = $Body[$key] }
            }
            if ($SecretFields) {
                foreach ($key in $SecretFields.Keys) {
                    $payload[$key] = [System.Net.NetworkCredential]::new([string]::Empty, [securestring]$SecretFields[$key]).Password
                }
            }
            $json = ConvertTo-Json -InputObject $payload -Compress -Depth 4
            $payload.Clear()
            $request.Content = [System.Net.Http.StringContent]::new($json, [System.Text.UTF8Encoding]::new($false), 'application/json')
            $json = $null
        }

        $task = $client.SendAsync($request)
        while (-not $task.Wait($script:DistillHeartbeatMilliseconds)) {
            if ($Heartbeat) { Write-Host '.' -NoNewline }
        }
        if ($Heartbeat) { Write-Host '' }

        $response = $task.Result
        $outcome.StatusCode = [int]$response.StatusCode
        $outcome.Success = $response.IsSuccessStatusCode
        if ($null -ne $response.Headers.RetryAfter -and $null -ne $response.Headers.RetryAfter.Delta) {
            $outcome.RetryAfterSeconds = [int][Math]::Ceiling($response.Headers.RetryAfter.Delta.TotalSeconds)
        }
        if ($outcome.Success) {
            $text = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            if (-not [string]::IsNullOrWhiteSpace($text)) {
                try {
                    $outcome.Data = ConvertFrom-Json -InputObject $text -NoEnumerate -DateKind String
                }
                catch {
                    $outcome.Success = $false
                    $outcome.Failure = 'unreadable'
                }
            }
        }
        $response.Dispose()
    }
    catch {
        if ($Heartbeat) { Write-Host '' }
        $chain = @()
        $current = $_.Exception
        while ($null -ne $current) {
            if ($current -is [System.Management.Automation.PipelineStoppedException]) { throw }
            $chain += $current
            $current = $current.InnerException
        }
        $timedOut = $chain | Where-Object { $_ -is [System.OperationCanceledException] -or $_ -is [System.TimeoutException] }
        $outcome.Failure = if ($timedOut) { 'timeout' } else { 'connection' }
    }
    finally {
        $request.Dispose()
        $client.Dispose()
    }

    return $outcome
}

function Stop-DistillScript {
    param([Parameter(Mandatory)][string]$Message)
    Write-Host ''
    Write-Host $Message -ForegroundColor Red
    exit 1
}

function Get-DistillApiNotRunningText {
    $startScript = Join-Path $script:DistillScriptsDir 'start-distill.ps1'
    return "Die Distill-API läuft nicht (unter $($script:DistillBaseUrl) antwortet niemand). " +
        "Öffne ein zweites PowerShell-Fenster und starte sie dort mit:  pwsh -File `"$startScript`"  " +
        "Warte, bis dort 'Now listening on' steht, und starte dieses Skript dann noch einmal."
}

function Get-DistillFailureText {
    param(
        [Parameter(Mandatory)]$Response,
        [hashtable]$Messages = @{}
    )

    if ($Response.Failure -eq 'connection') { return Get-DistillApiNotRunningText }
    if ($Response.Failure -eq 'timeout') {
        return $(if ($Messages.ContainsKey('timeout')) { $Messages['timeout'] } else { 'Die API hat nicht rechtzeitig geantwortet (Zeitüberschreitung).' })
    }
    if ($Response.Failure -eq 'unreadable') {
        return "Die API hat mit Status $($Response.StatusCode) geantwortet, aber die Antwort war nicht lesbar. Das passt vermutlich nicht zu diesem Skript."
    }

    $code = $Response.StatusCode
    if ($code -ge 300 -and $code -lt 400) {
        return "Fehler (Status $code): Die API hat auf eine andere Adresse verwiesen. Das Skript folgt keiner Weiterleitung, damit dein Passwort nie an eine andere Adresse geschickt wird. Prüfe, ob unter $($script:DistillBaseUrl) wirklich die Distill-API läuft."
    }
    if ($Messages.ContainsKey($code)) { return "Fehler (Status $code): $($Messages[$code])" }

    $common = switch ($code) {
        403 { 'Die API hat die Anfrage abgelehnt. Sie verlangt einen Schutz-Header, den dieses Skript sendet; vermutlich passen API und Skript nicht zusammen.' }
        401 { 'Du bist bei Distill nicht (mehr) angemeldet. Starte das Skript noch einmal; es fragt dann nach deinem Distill-Passwort.' }
        400 { 'Die API hat die Eingabe abgelehnt.' }
        404 { 'Die API kennt diese Adresse oder dieses Objekt nicht.' }
        409 { 'Die API meldet einen Konflikt mit dem aktuellen Zustand.' }
        500 { 'Die API meldet einen internen Fehler. Schau im Fenster nach, in dem die API läuft; dort steht der Fehlertyp.' }
        default { 'Unerwartete Antwort der API.' }
    }
    return "Fehler (Status $code): $common"
}

function Invoke-DistillStep {
    param(
        [Parameter(Mandatory)][ValidateSet('GET', 'POST', 'PUT', 'DELETE')][string]$Method,
        [Parameter(Mandatory)][string]$Path,
        [hashtable]$Body,
        [hashtable]$SecretFields,
        [hashtable]$Messages = @{},
        [int[]]$Tolerate = @(),
        [int]$TimeoutSeconds = $script:DistillDefaultTimeoutSeconds,
        [switch]$Heartbeat
    )

    $response = Invoke-DistillApi -Method $Method -Path $Path -Body $Body -SecretFields $SecretFields `
        -TimeoutSeconds $TimeoutSeconds -Heartbeat:$Heartbeat
    if ($response.Success -or ($response.StatusCode -in $Tolerate)) { return $response }
    Stop-DistillScript (Get-DistillFailureText -Response $response -Messages $Messages)
}

function Get-DistillList {
    param([Parameter(Mandatory)][string]$Path, [hashtable]$Messages = @{})
    $response = Invoke-DistillStep -Method GET -Path $Path -Messages $Messages
    return , @($response.Data)
}

function Get-DistillPage {
    param([Parameter(Mandatory)][string]$Path, [hashtable]$Messages = @{})
    $response = Invoke-DistillStep -Method GET -Path $Path -Messages $Messages
    $items = @($response.Data.items)
    return [pscustomobject]@{ Items = $items; TotalCount = [int]$response.Data.totalCount }
}

function Assert-DistillApiRunning {
    $probe = Invoke-DistillApi -Method GET -Path $script:DistillSessionPath -TimeoutSeconds 5
    if ($probe.Failure -eq 'connection' -or $probe.Failure -eq 'timeout') {
        Stop-DistillScript (Get-DistillApiNotRunningText)
    }
}

function ConvertTo-DistillScreenText {
    param($Text, [int]$MaxLength = 0)
    if ($null -eq $Text) { return '' }
    $clean = [regex]::Replace([string]$Text, $script:DistillControlCharacters, ' ').Trim()
    if ($MaxLength -gt 0 -and $clean.Length -gt $MaxLength) { return $clean.Substring(0, $MaxLength - 1) + '…' }
    return $clean
}

function ConvertTo-DistillLocalTime {
    param($Value)
    if ($null -eq $Value) { return 'nie' }
    $parsed = [DateTimeOffset]::MinValue
    if (-not [DateTimeOffset]::TryParse([string]$Value, [cultureinfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::AssumeUniversal, [ref]$parsed)) {
        return 'unbekannt'
    }
    return $parsed.ToLocalTime().ToString('dd.MM.yyyy HH:mm', [cultureinfo]::InvariantCulture)
}

function ConvertTo-DistillPlatformName {
    param($Value)
    return ConvertTo-DistillScreenText $Value
}

function Read-DistillYesNo {
    param([Parameter(Mandatory)][string]$Question, [bool]$Default)
    $suffix = if ($Default) { '[J/n]' } else { '[j/N]' }
    while ($true) {
        $answer = (Read-Host "$Question $suffix").Trim().ToLowerInvariant()
        if ($answer -eq '') { return $Default }
        if ($answer -in 'j', 'ja', 'y', 'yes') { return $true }
        if ($answer -in 'n', 'nein', 'no') { return $false }
        Write-Host 'Bitte mit j oder n antworten.' -ForegroundColor Yellow
    }
}

function Read-DistillNumber {
    param([Parameter(Mandatory)][string]$Question, [Parameter(Mandatory)][int]$Min, [Parameter(Mandatory)][int]$Max, $Default = $null)
    while ($true) {
        $suffix = if ($null -ne $Default) { " (Enter = $Default)" } else { '' }
        $answer = (Read-Host "$Question$suffix").Trim()
        if ($answer -eq '' -and $null -ne $Default) { return [int]$Default }
        $number = 0
        if ([int]::TryParse($answer, [ref]$number) -and $number -ge $Min -and $number -le $Max) { return $number }
        Write-Host "Bitte eine Zahl von $Min bis $Max eingeben." -ForegroundColor Yellow
    }
}

function Read-DistillRequiredText {
    param([Parameter(Mandatory)][string]$Question, [int]$MaxLength = 200)
    while ($true) {
        $answer = (Read-Host $Question).Trim()
        if ($answer -ne '' -and $answer.Length -le $MaxLength) { return $answer }
        Write-Host "Bitte etwas eingeben (höchstens $MaxLength Zeichen)." -ForegroundColor Yellow
    }
}

function Read-DistillSecret {
    param([Parameter(Mandatory)][string]$Question)
    while ($true) {
        $secret = Read-Host $Question -AsSecureString
        if ($secret.Length -gt 0) { return $secret }
        Write-Host 'Die Eingabe war leer. Bitte noch einmal.' -ForegroundColor Yellow
    }
}

function Test-DistillMicrosoftAccount {
    param([Parameter(Mandatory)]$Account)
    return [string]$Account.authKind -eq $script:DistillMicrosoftAuthKind
}

function Test-DistillSignInNeeded {
    param([Parameter(Mandatory)]$Account)
    if (-not (Test-DistillMicrosoftAccount $Account)) { return $false }
    return [bool]$Account.needsSignIn -or [string]$Account.lastError -eq $script:DistillSignInRequiredError
}

function Format-DistillWaitTime {
    param([int]$Seconds)
    $minutes = [Math]::Max(1, [int][Math]::Ceiling($Seconds / $script:DistillSecondsPerMinute))
    if ($minutes -eq 1) { return 'einer Minute' }
    return "$minutes Minuten"
}

function Test-DistillSecretsEqual {
    param([Parameter(Mandatory)][securestring]$First, [Parameter(Mandatory)][securestring]$Second)
    $firstText = [System.Net.NetworkCredential]::new([string]::Empty, $First).Password
    $secondText = [System.Net.NetworkCredential]::new([string]::Empty, $Second).Password
    try {
        return [string]::Equals($firstText, $secondText, [System.StringComparison]::Ordinal)
    }
    finally {
        $firstText = $null
        $secondText = $null
    }
}

function Read-DistillNewOwnerPassword {
    param([Parameter(Mandatory)][int]$MinLength, [Parameter(Mandatory)][int]$MaxLength)
    while ($true) {
        $first = Read-DistillSecret ("Neues Distill-Passwort ({0} bis {1} Zeichen, die Eingabe bleibt unsichtbar)" -f $MinLength, $MaxLength)
        if ($first.Length -lt $MinLength -or $first.Length -gt $MaxLength) {
            $first.Dispose()
            Write-Host ("Das Passwort muss {0} bis {1} Zeichen lang sein. Ein Satz aus mehreren Wörtern ist leicht zu merken und trotzdem sicher." -f $MinLength, $MaxLength) -ForegroundColor Yellow
            continue
        }
        $second = Read-DistillSecret 'Dasselbe Passwort noch einmal (zur Kontrolle)'
        $same = Test-DistillSecretsEqual $first $second
        $second.Dispose()
        if ($same) { return $first }
        $first.Dispose()
        Write-Host 'Die beiden Eingaben sind verschieden. Bitte noch einmal.' -ForegroundColor Yellow
    }
}

function Disconnect-DistillSession {
    if ($script:DistillCookies.GetCookies([uri]$script:DistillBaseUrl).Count -eq 0) { return }
    try {
        $null = Invoke-DistillApi -Method POST -Path "$($script:DistillSessionPath)/logout" -TimeoutSeconds 5
    }
    catch {
    }
}

function Connect-DistillSession {
    param([switch]$AllowSetup)
    $session = (Invoke-DistillStep -Method GET -Path $script:DistillSessionPath).Data
    if ($session.state -eq 'SignedIn') { return }

    if ($session.state -eq 'SetupRequired') {
        if (-not $AllowSetup) {
            Stop-DistillScript ("Distill hat noch kein Passwort. Lege es zuerst mit smoke-setup.ps1 fest:  pwsh -File `"{0}`"" -f (Join-Path $script:DistillScriptsDir 'smoke-setup.ps1'))
        }
        Write-Host ''
        Write-Host '--- Distill-Passwort festlegen ---' -ForegroundColor Cyan
        Write-Host 'Distill ist noch nicht geschützt. Lege jetzt das Passwort fest, mit dem du dich künftig anmeldest, im Browser und in diesen Skripten. Es gibt nur dieses eine Konto.'
        Write-Host 'Distill speichert das Passwort nicht selbst, nur einen nicht umkehrbaren Fingerabdruck davon. Vergessen? Dann setzt reset-password.ps1 es zurück; Postfächer, Notizen und Schlüssel bleiben dabei erhalten.'
        $password = Read-DistillNewOwnerPassword -MinLength ([int]$session.passwordMinLength) -MaxLength ([int]$session.passwordMaxLength)
        $response = Invoke-DistillApi -Method POST -Path "$($script:DistillSessionPath)/setup" -SecretFields @{ password = $password }
        $password.Dispose()
        $password = $null
        if ($response.StatusCode -eq 204) {
            Write-Host 'Passwort festgelegt. Du bist angemeldet.' -ForegroundColor Green
            return
        }
        if ($response.StatusCode -ne 409) {
            Stop-DistillScript (Get-DistillFailureText -Response $response -Messages @{ 400 = 'Die API hat das Passwort abgelehnt (zu kurz oder zu lang).' })
        }
        Write-Host 'Inzwischen hat jemand schon ein Passwort festgelegt, zum Beispiel im Browser. Melde dich damit an.' -ForegroundColor Yellow
    }

    for ($attempt = 1; $attempt -le $script:DistillLoginAttempts; $attempt++) {
        $password = Read-DistillSecret 'Distill-Passwort (die Eingabe bleibt unsichtbar)'
        $response = Invoke-DistillApi -Method POST -Path "$($script:DistillSessionPath)/login" -SecretFields @{ password = $password }
        $password.Dispose()
        $password = $null
        switch ($response.StatusCode) {
            204 { Write-Host 'Angemeldet.' -ForegroundColor Green; return }
            401 { Write-Host 'Das Passwort stimmt nicht.' -ForegroundColor Yellow }
            429 { Stop-DistillScript ("Zu viele falsche Passwörter. Distill nimmt erst in {0} wieder eine Anmeldung an. Passwort vergessen? reset-password.ps1 setzt es zurück." -f (Format-DistillWaitTime $response.RetryAfterSeconds)) }
            409 { Stop-DistillScript 'Distill hat kein Passwort mehr (es wurde zurückgesetzt). Starte smoke-setup.ps1, um ein neues festzulegen.' }
            default { Stop-DistillScript (Get-DistillFailureText -Response $response) }
        }
    }
    Stop-DistillScript 'Dreimal ein falsches Passwort. Starte das Skript noch einmal. Passwort vergessen? reset-password.ps1 setzt es zurück; Postfächer, Notizen und Schlüssel bleiben erhalten.'
}