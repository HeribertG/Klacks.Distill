# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Rebuilds only the web UI (Klacks.Distill.Ui) into the API's wwwroot, while the API keeps running: no API restart, no database step.
# The running API reads the UI files from wwwroot at every request, so a reload in the browser (F5) shows the new UI. It uses the same
# safe build as start-distill.ps1 (DistillUi.ps1): build into a staging folder, swap wwwroot only after a successful build; a failed
# build leaves the old UI in place. Only the UI changes: when the update also brings API changes, restart with start-distill.ps1.
# -NeuBauen: rebuild even if the build looks up to date.

param([switch]$NeuBauen)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DistillApi.ps1')
. (Join-Path $PSScriptRoot 'DistillUi.ps1')

Update-DistillUi -Force:$NeuBauen
Write-Host ''
Write-Host "Fertig. Lade Distill im Browser neu (F5): $($script:DistillBaseUrl.TrimEnd('/'))/" -ForegroundColor Green
