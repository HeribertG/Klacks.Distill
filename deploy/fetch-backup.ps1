# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Fetches the newest encrypted Distill dump from the server to this computer (owner decision U-4: the server keeps 14 days, the
# owner's computer is the second place). The dump stays encrypted (age); only the owner's private key opens it. Already fetched files
# are not fetched again, the size is checked after the copy, and local copies older than -KeepDays are deleted. Prints no secret.
# Meant for a daily scheduled task of the owner (registration: docs/deployment.md, "Backups"); never registered by itself.
#
# -Destination: local folder of the dumps (not below %TEMP%, which Storage Sense empties)
# -KeepDays:    how long local copies are kept

param(
    [string]$ServerHost = 'root@5.222.34.170',
    [string]$ServerKey = 'C:/SourceCode/Hetzner/distill_server_2026-12-04',
    [string]$RemoteFolder = '/srv/distill/backups',
    [string]$Destination = (Join-Path $HOME 'Klacks.Distill.Backups'),
    [int]$KeepDays = 60
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# Git for Windows' OpenSSH reads key files whatever their Windows ACL; the Windows OpenSSH refuses keys that other local users can read.
$gitSshFolder = Join-Path $env:ProgramFiles 'Git\usr\bin'
$ssh = if (Test-Path (Join-Path $gitSshFolder 'ssh.exe')) { Join-Path $gitSshFolder 'ssh.exe' } else { 'ssh' }
$scp = if (Test-Path (Join-Path $gitSshFolder 'scp.exe')) { Join-Path $gitSshFolder 'scp.exe' } else { 'scp' }

$sshOptions = @('-o', 'BatchMode=yes', '-o', 'ServerAliveInterval=30', '-i', $ServerKey)

New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$newest = (& $ssh @sshOptions $ServerHost "ls -1t $RemoteFolder/distill-*.dump.age 2>/dev/null | head -n1").Trim()
if (-not $newest) { throw "No dump found in $RemoteFolder on the server." }

$name = Split-Path $newest -Leaf
$local = Join-Path $Destination $name
if (Test-Path -LiteralPath $local) {
    Write-Host "Already here: $name"
}
else {
    $remoteSize = [long](& $ssh @sshOptions $ServerHost "stat -c %s '$newest'").Trim()
    Push-Location $Destination
    try {
        & $scp @sshOptions -q "${ServerHost}:$newest" "$name.partial"
    }
    finally {
        Pop-Location
    }
    if ((Get-Item -LiteralPath "$local.partial").Length -ne $remoteSize) {
        Remove-Item -LiteralPath "$local.partial" -Force
        throw "The copy of $name is incomplete."
    }
    Move-Item -LiteralPath "$local.partial" -Destination $local
    Write-Host "Fetched: $name ($remoteSize bytes)"
}

Get-ChildItem -LiteralPath $Destination -Filter 'distill-*.dump.age' |
    Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$KeepDays) } |
    Remove-Item -Force
