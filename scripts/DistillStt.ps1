# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Helpers of start-distill.ps1 for the optional local speech recognition (Klacks.Stt). Dot-source it; do not run it.
#
# Rule: Klacks.Stt is optional. Nothing here ever stops Distill from starting: a missing installation prints nothing, every
# other problem prints one plain German line, and the functions never throw. Start-DistillStt starts the program only when it is
# installed under <SttFolder>\app and nothing answers yet at its health address. The two settings Stt needs (model folder and
# address) are handed to the child process only (Start-Process -Environment); the environment of the calling script stays untouched.
# Stop-DistillStt stops only a process that this script started AND whose program file lies under the app folder. A start that does not
# become ready (timeout, early exit, Ctrl+C during the wait) stops the process it started before it ends.

$script:DistillSttDefaultFolder = Join-Path $env:USERPROFILE '.klacks\stt'
$script:DistillSttAppSubfolder = 'app'
$script:DistillSttModelsSubfolder = 'models'
$script:DistillSttExeName = 'Klacks.Stt.exe'
$script:DistillSttAddress = 'http://127.0.0.1:5095'
$script:DistillSttHealthPath = '/health'
$script:DistillSttModelDirectoryVariable = 'Stt__ModelDirectory'
$script:DistillSttUrlsVariable = 'ASPNETCORE_URLS'
$script:DistillSttStartTimeoutSeconds = 30
$script:DistillSttProbeTimeoutSeconds = 2
$script:DistillSttPollMilliseconds = 500

function Test-DistillSttHealthy {
    param([string]$Address = $script:DistillSttAddress)
    try {
        $response = Invoke-WebRequest -Uri "$($Address.TrimEnd('/'))$($script:DistillSttHealthPath)" -TimeoutSec $script:DistillSttProbeTimeoutSeconds -SkipHttpErrorCheck -NoProxy
        return $response.StatusCode -eq 200
    }
    catch {
        return $false
    }
}

function Test-DistillSttProcessInFolder {
    param($Process, [string]$AppFolder)
    try {
        $processPath = [System.IO.Path]::GetFullPath($Process.Path)
        $folderPath = [System.IO.Path]::GetFullPath($AppFolder).TrimEnd('\') + '\'
        return $processPath.StartsWith($folderPath, [System.StringComparison]::OrdinalIgnoreCase)
    }
    catch {
        return $false
    }
}

function Stop-DistillStt {
    param($Process, [string]$AppFolder, [switch]$Quiet)
    if ($null -eq $Process) { return }
    try {
        $Process.Refresh()
        if ($Process.HasExited) { return }
        if (-not (Test-DistillSttProcessInFolder -Process $Process -AppFolder $AppFolder)) { return }
        Stop-Process -Id $Process.Id -Force -ErrorAction Stop
        if (-not $Quiet) { Write-Host 'Spracherkennung (Klacks.Stt): beendet.' }
    }
    catch {
        Write-Host 'Spracherkennung (Klacks.Stt): konnte nicht beendet werden. Beende den Prozess Klacks.Stt bei Bedarf im Task-Manager.' -ForegroundColor Yellow
    }
}

function Start-DistillStt {
    param(
        [string]$SttFolder = $script:DistillSttDefaultFolder,
        [string]$Address = $script:DistillSttAddress,
        [int]$TimeoutSeconds = $script:DistillSttStartTimeoutSeconds
    )
    try {
        $appFolder = Join-Path $SttFolder $script:DistillSttAppSubfolder
        $exePath = Join-Path $appFolder $script:DistillSttExeName
        if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) { return $null }
        if (Test-DistillSttHealthy -Address $Address) {
            Write-Host "Spracherkennung (Klacks.Stt): läuft schon unter $Address."
            return $null
        }

        $environment = @{
            $script:DistillSttModelDirectoryVariable = (Join-Path $SttFolder $script:DistillSttModelsSubfolder)
            $script:DistillSttUrlsVariable           = $Address
        }
        $process = Start-Process -FilePath $exePath -WorkingDirectory $appFolder -WindowStyle Hidden -PassThru -Environment $environment
        $ready = $false
        try {
            $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
            while ([DateTime]::UtcNow -lt $deadline) {
                if ($process.HasExited) { break }
                if (Test-DistillSttHealthy -Address $Address) {
                    $ready = $true
                    Write-Host "Spracherkennung (Klacks.Stt): gestartet, bereit unter $Address."
                    return $process
                }
                Start-Sleep -Milliseconds $script:DistillSttPollMilliseconds
            }
        }
        finally {
            if (-not $ready) { Stop-DistillStt -Process $process -AppFolder $appFolder -Quiet }
        }
        Write-Host 'Spracherkennung (Klacks.Stt): liess sich nicht starten. Distill startet trotzdem; die Spracheingabe geht dann nicht.' -ForegroundColor Yellow
        return $null
    }
    catch {
        Write-Host 'Spracherkennung (Klacks.Stt): liess sich nicht starten. Distill startet trotzdem; die Spracheingabe geht dann nicht.' -ForegroundColor Yellow
        return $null
    }
}
