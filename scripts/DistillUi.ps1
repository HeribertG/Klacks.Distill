# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Helpers of start-distill.ps1 for the web UI (Klacks.Distill.Ui): build it into the API's wwwroot when needed, and open the browser once
# the API answers. Dot-source it after DistillApi.ps1 (it reads $script:DistillBaseUrl); do not run it.
#
# Rule: a failed or impossible UI build never stops the API. Every function reports in plain German what happened and what to do next,
# and Update-DistillUi never throws. The Angular builder empties its output folder before it builds, so the build goes into a
# staging folder (Klacks.Distill.Ui\dist\staging, configuration "staging") and replaces wwwroot only after the build and the check of
# index.html succeeded; a failed build leaves an existing wwwroot untouched. The swap uses Directory.Move (one rename: a locked file makes it fail as a whole, while Move-Item would move a folder file by file and leave a half-moved wwwroot behind).
#
# The browser is always opened at $script:DistillBaseUrl (127.0.0.1, never localhost): the session cookie belongs to the host name the
# browser used, so one fixed name keeps the sign-in.

$script:DistillUiRepositoryRoot = Split-Path $PSScriptRoot -Parent
$script:DistillUiPath = Join-Path $script:DistillUiRepositoryRoot 'Klacks.Distill.Ui'
$script:DistillUiWwwrootPath = Join-Path $script:DistillUiRepositoryRoot 'Klacks.Distill.Api\wwwroot'
$script:DistillUiStagingFolder = 'dist\staging'
$script:DistillUiPreviousFolder = 'dist\previous'
$script:DistillUiBuildScript = 'build:staging'
$script:DistillUiIndexFile = 'index.html'
$script:DistillUiSessionProbePath = '/api/session'
$script:DistillUiStartTimeoutSeconds = 600
$script:DistillUiProbeIntervalSeconds = 2
$script:DistillUiFallbackScripts = 'smoke-setup.ps1 und smoke-run.ps1'
$script:DistillNodeMinimumVersions = @{ 22 = [version]'22.22.3'; 24 = [version]'24.15.0' }
$script:DistillNodeFirstOpenEndedMajor = 26

function Get-DistillNodeVersionText {
    if (-not (Get-Command node -CommandType Application -ErrorAction SilentlyContinue)) { return $null }
    $raw = & node --version 2>$null
    if ($LASTEXITCODE -ne 0 -or -not $raw) { return $null }
    return ([string]($raw | Select-Object -First 1)).Trim()
}

function Test-DistillNodeVersion {
    param([string]$VersionText)
    if ($VersionText -notmatch '^v?(\d+)\.(\d+)\.(\d+)') { return $false }
    $major = [int]$Matches[1]
    $version = [version]::new($major, [int]$Matches[2], [int]$Matches[3])
    if ($major -ge $script:DistillNodeFirstOpenEndedMajor) { return $true }
    if ($script:DistillNodeMinimumVersions.ContainsKey($major)) { return $version -ge $script:DistillNodeMinimumVersions[$major] }
    return $false
}

function Get-DistillNpmCommand {
    $found = Get-Command npm.cmd -CommandType Application -ErrorAction SilentlyContinue
    if (-not $found) { $found = Get-Command npm -CommandType Application -ErrorAction SilentlyContinue }
    return $found | Select-Object -First 1
}

function Test-DistillUiBuildNeeded {
    param(
        [string]$UiPath = $script:DistillUiPath,
        [string]$WwwrootPath = $script:DistillUiWwwrootPath
    )
    $indexPath = Join-Path $WwwrootPath $script:DistillUiIndexFile
    if (-not (Test-Path -LiteralPath $indexPath)) { return $true }
    $builtAt = (Get-Item -LiteralPath $indexPath).LastWriteTimeUtc
    $sources = @(Get-ChildItem -LiteralPath (Join-Path $UiPath 'src') -Recurse -File -ErrorAction SilentlyContinue)
    foreach ($name in 'package.json', 'package-lock.json', 'angular.json', 'tsconfig*.json') {
        $sources += @(Get-ChildItem -Path (Join-Path $UiPath $name) -File -ErrorAction SilentlyContinue)
    }
    if ($sources.Count -eq 0) { return $true }
    $newest = ($sources | Measure-Object -Property LastWriteTimeUtc -Maximum).Maximum
    return $newest -gt $builtAt
}

function Test-DistillUiInstallNeeded {
    param([string]$UiPath = $script:DistillUiPath)
    $installed = Join-Path $UiPath 'node_modules\.package-lock.json'
    if (-not (Test-Path -LiteralPath $installed)) { return $true }
    $lock = Join-Path $UiPath 'package-lock.json'
    return (Get-Item -LiteralPath $lock).LastWriteTimeUtc -gt (Get-Item -LiteralPath $installed).LastWriteTimeUtc
}

function Publish-DistillUiBuild {
    param(
        [Parameter(Mandatory)][string]$StagingPath,
        [Parameter(Mandatory)][string]$WwwrootPath,
        [Parameter(Mandatory)][string]$PreviousPath
    )
    $hadOld = Test-Path -LiteralPath $WwwrootPath
    $movedOld = $false
    try {
        if (Test-Path -LiteralPath $PreviousPath) { Remove-Item -LiteralPath $PreviousPath -Recurse -Force -ErrorAction Stop }
        if ($hadOld) {
            [System.IO.Directory]::Move($WwwrootPath, $PreviousPath)
            $movedOld = $true
        }
        [System.IO.Directory]::Move($StagingPath, $WwwrootPath)
    }
    catch {
        if ($movedOld) {
            try { [System.IO.Directory]::Move($PreviousPath, $WwwrootPath) } catch { $null = $_ }
        }
        return $false
    }
    if ($hadOld) {
        try { Remove-Item -LiteralPath $PreviousPath -Recurse -Force -ErrorAction Stop } catch { $null = $_ }
    }
    return $true
}

function Write-DistillUiProblem {
    param([string]$What, [string]$Next, [bool]$KeepsOldBuild)
    Write-Host "Weboberfläche: $What" -ForegroundColor Yellow
    if ($Next) { Write-Host $Next -ForegroundColor Yellow }
    if ($KeepsOldBuild) {
        Write-Host 'Die API startet trotzdem. Distill zeigt die ältere Version der Oberfläche, die schon da ist.' -ForegroundColor Yellow
    }
    else {
        Write-Host "Die API startet trotzdem, aber ohne Oberfläche. Einrichten und den Abruf starten geht weiter mit $($script:DistillUiFallbackScripts) (beide fragen nach demselben Passwort)." -ForegroundColor Yellow
    }
}

function Update-DistillUi {
    param(
        [string]$UiPath = $script:DistillUiPath,
        [string]$WwwrootPath = $script:DistillUiWwwrootPath,
        [switch]$Force
    )
    $hasOldBuild = Test-Path -LiteralPath (Join-Path $WwwrootPath $script:DistillUiIndexFile)
    $stagingPath = Join-Path $UiPath $script:DistillUiStagingFolder
    $previousPath = Join-Path $UiPath $script:DistillUiPreviousFolder
    $locationPushed = $false
    try {
        if (-not (Test-Path -LiteralPath (Join-Path $UiPath 'package.json'))) {
            Write-DistillUiProblem 'Der Ordner Klacks.Distill.Ui fehlt, darum lässt sich die Oberfläche nicht bauen.' 'Er gehört zum Programm; lade Distill noch einmal vollständig herunter.' $hasOldBuild
            return
        }
        if (-not $Force -and -not (Test-DistillUiBuildNeeded -UiPath $UiPath -WwwrootPath $WwwrootPath)) {
            Write-Host 'Weboberfläche: ist schon gebaut und aktuell.'
            return
        }

        $nodeVersion = Get-DistillNodeVersionText
        $npm = Get-DistillNpmCommand
        if (-not $nodeVersion -or -not $npm) {
            Write-DistillUiProblem 'Zum Bauen fehlt Node.js (ein kostenloses Programm).' 'Lade es von https://nodejs.org herunter (grosse Schaltfläche «LTS»), installiere es und öffne danach ein neues PowerShell-Fenster. Starte dann dieses Skript noch einmal.' $hasOldBuild
            return
        }
        if (-not (Test-DistillNodeVersion -VersionText $nodeVersion)) {
            Write-DistillUiProblem "Auf diesem Rechner ist Node.js $nodeVersion installiert. Das passt nicht: Distill braucht Version 22 (ab 22.22.3), Version 24 (ab 24.15.0) oder 26 und neuer." 'Lade von https://nodejs.org die Version «LTS» herunter, installiere sie und öffne danach ein neues PowerShell-Fenster. Starte dann dieses Skript noch einmal.' $hasOldBuild
            return
        }

        if ($Force) {
            Write-Host 'Weboberfläche: Sie wird auf deinen Wunsch neu gebaut. Das dauert ungefähr ein bis zwei Minuten.'
        }
        elseif ($hasOldBuild) {
            Write-Host 'Weboberfläche: Sie wird neu gebaut, weil ihr Quellcode neuer ist. Das dauert ungefähr ein bis zwei Minuten.'
        }
        else {
            Write-Host 'Weboberfläche: Sie wird zum ersten Mal gebaut. Das dauert ein paar Minuten und braucht eine Internetverbindung (es werden einige hundert MB geladen). Schliesse dieses Fenster nicht.'
        }

        Push-Location -LiteralPath $UiPath
        $locationPushed = $true
        if (Test-DistillUiInstallNeeded -UiPath $UiPath) {
            Write-Host 'Weboberfläche: Zuerst werden die Bausteine aus dem Internet geladen …'
            & $npm.Source ci --no-audit --no-fund
            if ($LASTEXITCODE -ne 0) {
                Write-DistillUiProblem 'Die Bausteine liessen sich nicht laden. Meist fehlt die Internetverbindung.' 'Prüfe sie und starte dieses Skript noch einmal.' $hasOldBuild
                return
            }
        }

        if (Test-Path -LiteralPath $stagingPath) { Remove-Item -LiteralPath $stagingPath -Recurse -Force -ErrorAction Stop }
        Write-Host 'Weboberfläche: Die Oberfläche wird gebaut …'
        & $npm.Source run $script:DistillUiBuildScript
        $built = ($LASTEXITCODE -eq 0) -and (Test-Path -LiteralPath (Join-Path $stagingPath $script:DistillUiIndexFile))
        if (-not $built) {
            Write-DistillUiProblem 'Das Bauen ist fehlgeschlagen (die Meldungen stehen weiter oben).' 'Starte dieses Skript noch einmal. Hilft das nicht, gib die Meldungen weiter oben weiter, damit jemand nachschauen kann.' $hasOldBuild
            return
        }

        if (-not (Publish-DistillUiBuild -StagingPath $stagingPath -WwwrootPath $WwwrootPath -PreviousPath $previousPath)) {
            Write-DistillUiProblem 'Die neue Oberfläche liess sich nicht an ihren Platz legen (vielleicht hält ein anderes Programm den Ordner Klacks.Distill.Api\wwwroot offen).' 'Schliesse andere Fenster, in denen Distill läuft, und starte dieses Skript noch einmal.' (Test-Path -LiteralPath (Join-Path $WwwrootPath $script:DistillUiIndexFile))
            return
        }
        Write-Host 'Weboberfläche: fertig gebaut.'
    }
    catch {
        Write-DistillUiProblem "Beim Bauen ist etwas Unerwartetes passiert ($($_.Exception.GetType().Name))." 'Starte dieses Skript noch einmal.' (Test-Path -LiteralPath (Join-Path $WwwrootPath $script:DistillUiIndexFile))
    }
    finally {
        if ($locationPushed) { Pop-Location }
    }
}

$script:DistillBrowserJobScript = {
    param([string]$ProbeUrl, [string]$PageUrl, [int]$TimeoutSeconds, [int]$IntervalSeconds)
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri $ProbeUrl -TimeoutSec $IntervalSeconds -SkipHttpErrorCheck -NoProxy
            if ($response.StatusCode -eq 200) {
                [Console]::WriteLine("Distill ist bereit. Der Browser öffnet sich jetzt mit $PageUrl")
                try {
                    Start-Process $PageUrl
                }
                catch {
                    [Console]::WriteLine("Der Browser liess sich nicht öffnen. Öffne bitte selbst diese Adresse: $PageUrl")
                }
                return 'Answered'
            }
        }
        catch {
            $null = $_
        }
        Start-Sleep -Seconds $IntervalSeconds
    }
    [Console]::WriteLine("Distill hat in $([int]($TimeoutSeconds / 60)) Minuten nicht geantwortet, darum öffnet sich der Browser nicht von selbst. Sobald hier «Now listening on» steht, öffne bitte selbst diese Adresse: $PageUrl")
    return 'Timeout'
}

function Start-DistillBrowserWhenReady {
    param(
        [string]$BaseUrl = $script:DistillBaseUrl,
        [int]$TimeoutSeconds = $script:DistillUiStartTimeoutSeconds,
        [int]$IntervalSeconds = $script:DistillUiProbeIntervalSeconds
    )
    $pageUrl = "$($BaseUrl.TrimEnd('/'))/"
    $probeUrl = "$($BaseUrl.TrimEnd('/'))$($script:DistillUiSessionProbePath)"
    try {
        return Start-ThreadJob -ScriptBlock $script:DistillBrowserJobScript -ArgumentList $probeUrl, $pageUrl, $TimeoutSeconds, $IntervalSeconds
    }
    catch {
        Write-Host "Der Browser öffnet sich nicht von selbst. Öffne bitte, sobald die API bereit ist, diese Adresse: $pageUrl" -ForegroundColor Yellow
        return $null
    }
}

function Stop-DistillBrowserJob {
    param($Job)
    if ($null -eq $Job) { return }
    try {
        Stop-Job -Job $Job -ErrorAction SilentlyContinue
        Remove-Job -Job $Job -Force -ErrorAction SilentlyContinue
    }
    catch {
        $null = $_
    }
}
