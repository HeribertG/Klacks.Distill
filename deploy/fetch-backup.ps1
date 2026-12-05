# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Fetches the newest encrypted Distill backup (the dump and its key ring archive) from the server to this computer (owner decision
# U-4: the server keeps 14 days, the owner's computer is the second place). It signs in as the server user "distill-fetch", which
# may only run distill-fetch-serve (deploy/fetch-serve.sh, forced in its authorized_keys): it can read the backups, nothing else, and
# the key cannot open a shell or change anything. Both files stay encrypted (age); only the owner's private key opens them. Already
# fetched backups are not fetched again, the sizes are checked, and local copies older than -KeepDays are deleted. Prints no secret.
# Meant for a daily scheduled task of the owner (registration: docs/deployment.md, "Backups"); never registered by itself.
#
# -FetchKey:    the private key of distill-fetch on this computer (only the current Windows user may read it)
# -Destination: local folder of the backups (not below %TEMP%, which Storage Sense empties)
# -KeepDays:    how long local copies are kept

param(
    [string]$ServerHost = 'distill-fetch@5.222.34.170',
    [string]$FetchKey = 'C:/SourceCode/Hetzner/distill_fetch_ed25519',
    [string]$Destination = (Join-Path $HOME 'Klacks.Distill.Backups'),
    [int]$KeepDays = 60
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# Git for Windows' OpenSSH reads key files whatever their Windows ACL; the Windows OpenSSH refuses keys that other local users can read.
$gitSsh = Join-Path $env:ProgramFiles 'Git\usr\bin\ssh.exe'
$ssh = if (Test-Path $gitSsh) { $gitSsh } else { 'ssh' }
$sshArguments = @('-o', 'BatchMode=yes', '-o', 'ServerAliveInterval=30', '-i', $FetchKey, $ServerHost)
$nameRule = '^distill-(nightly|pre-deploy)-\d{8}T\d{6}Z$'

# Streams the standard output of one server command into a file, byte for byte (no PowerShell text pipeline in between).
function Save-RemoteStream([string]$Command, [string]$Path) {
    $start = [System.Diagnostics.ProcessStartInfo]::new($ssh)
    foreach ($argument in $sshArguments + $Command) { $start.ArgumentList.Add($argument) }
    $start.RedirectStandardOutput = $true
    $start.UseShellExecute = $false
    $process = [System.Diagnostics.Process]::Start($start)
    $file = [System.IO.File]::Create($Path)
    try { $process.StandardOutput.BaseStream.CopyTo($file) } finally { $file.Dispose() }
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "The server refused '$($Command.Split(' ')[0])' (exit code $($process.ExitCode))." }
}

function Get-RemoteFile([string]$Command, [string]$Path, [long]$Size) {
    Save-RemoteStream $Command "$Path.partial"
    if ((Get-Item -LiteralPath "$Path.partial").Length -ne $Size) {
        Remove-Item -LiteralPath "$Path.partial" -Force
        throw "The copy of $(Split-Path $Path -Leaf) is incomplete."
    }
    Move-Item -LiteralPath "$Path.partial" -Destination $Path -Force
}

New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$newest = ((& $ssh @sshArguments 'newest') | Select-Object -First 1).Trim() -split ' '
if ($newest.Count -ne 3 -or $newest[0] -cnotmatch $nameRule) { throw 'The server answered no readable backup name.' }
$name = $newest[0]
$dumpSize = [long]$newest[1]
$keyringSize = [long]$newest[2]

$dump = Join-Path $Destination "$name.dump.age"
$keyring = Join-Path $Destination "$name.keyring.tar.age"
if (Test-Path -LiteralPath $dump) {
    Write-Host "Already here: $name"
}
else {
    Get-RemoteFile "dump $name" $dump $dumpSize
    if ($keyringSize -gt 0) { Get-RemoteFile "keyring $name" $keyring $keyringSize }
    else { Write-Warning "The backup $name has no key ring archive." }
    Write-Host "Fetched: $name ($dumpSize + $keyringSize bytes)"
}

Get-ChildItem -LiteralPath $Destination -Filter 'distill-*.age' |
    Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$KeepDays) } |
    Remove-Item -Force
