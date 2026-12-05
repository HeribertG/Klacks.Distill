# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Builds a Distill release on the build runner and installs it on the Distill server (native installation, docs/deployment.md).
# Steps: a git bundle of -Ref (works for local branches that are never pushed) goes to the runner; build-release.sh builds UI, API,
# WhatsApp helper and Klacks.Stt there under the runner's heavy lock; the archive comes back to THIS computer and goes on to the
# server (the server's key never leaves this computer, the runner never talks to the server); install-release.sh on the server
# writes an encrypted dump first, unpacks, switches /opt/distill/current, restarts the services, checks them and switches back on a
# failed check. Prints no secret.
#
# -RepositoryPath: the Distill working copy to build from (default: the repository this script lies in)
# -Ref:            commit, branch or tag to build (default HEAD)
# -SkipInstall:    only build and fetch the archive

param(
    [string]$RepositoryPath = (Split-Path $PSScriptRoot -Parent),
    [string]$Ref = 'HEAD',
    [string]$RunnerHost = 'root@srv1808980.hstgr.cloud',
    [string]$RunnerKey = 'C:\SourceCode\.worktrees\ci\hostinger_key',
    [string]$RunnerWork = '/srv/klacks-ci/work/distill-release',
    [string]$RunnerLock = '/srv/klacks-ci/heavy.lock',
    [string]$ServerHost = 'root@5.222.34.170',
    [string]$ServerKey = 'C:\SourceCode\Hetzner\distill_server_2026-12-04',
    [string]$LocalReleases = (Join-Path $HOME 'Klacks.Distill.Releases'),
    [switch]$SkipInstall
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$sshOptions = @('-o', 'BatchMode=yes', '-o', 'ServerAliveInterval=30')

function Invoke-Remote([string]$Target, [string]$Key, [string]$Command) {
    & ssh @sshOptions -i $Key $Target $Command
}

function Copy-ToRemote([string]$Target, [string]$Key, [string[]]$Files, [string]$Folder) {
    & scp @sshOptions -q -i $Key @Files "${Target}:$Folder/"
}

$commit = (& git -C $RepositoryPath rev-parse --verify "$Ref^{commit}").Trim()
$dirty = & git -C $RepositoryPath status --porcelain --untracked-files=no
if ($Ref -eq 'HEAD' -and $dirty) {
    Write-Warning 'The working copy has uncommitted changes; they are NOT part of the release (only commits are bundled).'
}
Write-Host "Building commit $commit"

New-Item -ItemType Directory -Force -Path $LocalReleases | Out-Null
$bundle = Join-Path $LocalReleases 'distill.bundle'
$branch = "release-$($commit.Substring(0, 10))"
& git -C $RepositoryPath branch -f $branch $commit | Out-Null
try {
    & git -C $RepositoryPath bundle create $bundle $branch 2>$null | Out-Null
}
finally {
    & git -C $RepositoryPath branch -D $branch | Out-Null
}

Invoke-Remote $RunnerHost $RunnerKey "mkdir -p $RunnerWork/in"
Copy-ToRemote $RunnerHost $RunnerKey @($bundle, (Join-Path $PSScriptRoot 'build-release.sh')) "$RunnerWork/in"
$buildOutput = Invoke-Remote $RunnerHost $RunnerKey "flock -o $RunnerLock bash $RunnerWork/in/build-release.sh $RunnerWork $RunnerWork/in/distill.bundle $commit"
$buildOutput | Where-Object { $_ -notmatch '^RELEASE_FILE=' } | ForEach-Object { Write-Host $_ }
$remoteArchive = ($buildOutput | Where-Object { $_ -match '^RELEASE_FILE=' } | Select-Object -Last 1) -replace '^RELEASE_FILE=', ''
if (-not $remoteArchive) { throw 'The runner reported no release file.' }

$archiveName = Split-Path $remoteArchive -Leaf
& scp @sshOptions -q -i $RunnerKey "${RunnerHost}:$remoteArchive" "${RunnerHost}:$remoteArchive.sha256" $LocalReleases
$localArchive = Join-Path $LocalReleases $archiveName
$expected = ((Get-Content "$localArchive.sha256" -Raw).Trim() -split '\s+')[0]
$actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $localArchive).Hash.ToLowerInvariant()
if ($expected -ne $actual) { throw "SHA-256 of $archiveName differs after the download from the runner." }
Remove-Item -LiteralPath $bundle -Force
Write-Host "Release archive: $localArchive"

if ($SkipInstall) { return }

Invoke-Remote $ServerHost $ServerKey 'install -d -m 0700 /root/distill-incoming'
Copy-ToRemote $ServerHost $ServerKey @($localArchive, "$localArchive.sha256") '/root/distill-incoming'
Invoke-Remote $ServerHost $ServerKey "/usr/local/sbin/distill-install-release /root/distill-incoming/$archiveName"

Get-ChildItem -LiteralPath $LocalReleases -Filter 'distill-*.tar.gz' | Sort-Object LastWriteTime -Descending |
    Select-Object -Skip 3 | ForEach-Object { Remove-Item -LiteralPath $_.FullName, "$($_.FullName).sha256" -Force -ErrorAction SilentlyContinue }
