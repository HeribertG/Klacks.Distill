# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Shared helpers of the three smoke-run scripts: the one place for the base address and the request guard header,
# one function for every HTTP call, and the prompts. Dot-source it; do not run it.
#
# Secret rule: a secret is only ever a SecureString. Invoke-DistillApi turns it into text for the single request body
# in memory and never prints, logs or stores it. A failed call yields only the status code and a fixed sentence,
# never the request body and never the response body.

$script:DistillBaseUrl = 'http://127.0.0.1:5080'
$script:DistillGuardHeaderName = 'X-Distill-Request'
$script:DistillGuardHeaderValue = '1'
$script:DistillScriptsDir = $PSScriptRoot
$script:DistillHeartbeatMilliseconds = 5000
$script:DistillDefaultTimeoutSeconds = 30
$script:DistillControlCharacters = '[\p{Cc}\p{Cf}]'
$script:DistillMicrosoftAuthKind = 'MicrosoftOAuth'
$script:DistillSignInRequiredError = 'SignInRequired'

function Invoke-DistillApi {
    param(
        [Parameter(Mandatory)][ValidateSet('GET', 'POST', 'PUT', 'DELETE')][string]$Method,
        [Parameter(Mandatory)][string]$Path,
        [hashtable]$Body,
        [hashtable]$SecretFields,
        [int]$TimeoutSeconds = $script:DistillDefaultTimeoutSeconds,
        [switch]$Heartbeat
    )

    $outcome = [pscustomobject]@{ Success = $false; StatusCode = 0; Failure = $null; Data = $null }

    $handler = [System.Net.Http.HttpClientHandler]::new()
    $handler.UseProxy = $false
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
    if ($Messages.ContainsKey($code)) { return "Fehler (Status $code): $($Messages[$code])" }

    $common = switch ($code) {
        403 { 'Die API hat die Anfrage abgelehnt. Sie verlangt einen Schutz-Header, den dieses Skript sendet; vermutlich passen API und Skript nicht zusammen.' }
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

function Assert-DistillApiRunning {
    $probe = Invoke-DistillApi -Method GET -Path '/api/llm/providers' -TimeoutSeconds 5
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
