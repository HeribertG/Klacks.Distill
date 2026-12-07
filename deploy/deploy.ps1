# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7

# Builds a Distill release on the build runner and installs it on the Distill server (native installation, docs/deployment.md).
# Steps: a git bundle of -Ref (works for local branches that are never pushed) goes to the runner; build-release.sh builds UI, API,
# WhatsApp helper and Klacks.Stt there under the runner's heavy lock (the Signal helper distill-sm is not built: this script downloads
# the linux-amd64 binary and its notices from the sm-build release in deploy/distill-sm.pin with the owner's gh, a draft is enough,
# checks both against the pinned SHA-256 and sends them along); the archive comes back to THIS computer and goes on to the
# server (the server's key never leaves this computer, the runner never talks to the server); install-release.sh on the server
# writes an encrypted dump first, unpacks, switches /opt/distill/current, restarts the services, checks them and switches back on a
# failed check. While the first setup is open, the end of the install shows the setup link (it holds the one-time setup code); with
# -HideSetupLink it only names `sudo distill-setup-link`. Prints no other secret.
#
# -RepositoryPath: the Distill working copy to build from (default: the repository this script lies in)
# -Ref:            commit, branch or tag to build (default HEAD)
# -SkipInstall:    only build and fetch the archive
# -HideSetupLink:  do not print the setup link (for agents and automation, whose output is logged); the owner then runs
#                  `sudo distill-setup-link` on the server

param(
    [string]$RepositoryPath = (Split-Path $PSScriptRoot -Parent),
    [string]$Ref = 'HEAD',
    [string]$RunnerHost = 'root@srv1808980.hstgr.cloud',
    [string]$RunnerKey = 'C:/SourceCode/.worktrees/ci/hostinger_key',
    [string]$RunnerWork = '/srv/klacks-ci/work/distill-release',
    [string]$RunnerLock = '/srv/klacks-ci/heavy.lock',
    [string]$ServerHost = 'root@5.222.34.170',
    [string]$ServerKey = 'C:/SourceCode/Hetzner/distill_server_2026-12-04',
    [string]$LocalReleases = (Join-Path $HOME 'Klacks.Distill.Releases'),
    [string]$SmRepository = 'HeribertG/Klacks.Distill',
    [switch]$SkipInstall,
    [switch]$HideSetupLink
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# Git for Windows' OpenSSH reads key files whatever their Windows ACL; the Windows OpenSSH refuses keys that other local users can read.
$gitSshFolder = Join-Path $env:ProgramFiles 'Git\usr\bin'
$ssh = if (Test-Path (Join-Path $gitSshFolder 'ssh.exe')) { Join-Path $gitSshFolder 'ssh.exe' } else { 'ssh' }
$scp = if (Test-Path (Join-Path $gitSshFolder 'scp.exe')) { Join-Path $gitSshFolder 'scp.exe' } else { 'scp' }

$sshOptions = @('-o', 'BatchMode=yes', '-o', 'ServerAliveInterval=30')

function Invoke-Remote([string]$Target, [string]$Key, [string]$Command) {
    & $ssh @sshOptions -i $Key $Target $Command
}

# scp is always called inside $LocalReleases with bare file names: a Windows path with a drive letter would be read as a host name.
function Copy-ToRemote([string]$Target, [string]$Key, [string[]]$FileNames, [string]$Folder) {
    & $scp @sshOptions -q -i $Key -- @FileNames "${Target}:$Folder/"
}

$commit = (& git -C $RepositoryPath rev-parse --verify "$Ref^{commit}").Trim()
$dirty = & git -C $RepositoryPath status --porcelain --untracked-files=no
if ($Ref -eq 'HEAD' -and $dirty) {
    Write-Warning 'The working copy has uncommitted changes; they are NOT part of the release (only commits are bundled).'
}
Write-Host "Building commit $commit"

New-Item -ItemType Directory -Force -Path $LocalReleases | Out-Null
$bundle = Join-Path $LocalReleases 'distill.bundle'
$buildScript = Join-Path $LocalReleases 'build-release.sh'
$smFolder = Join-Path $LocalReleases 'distill-sm'
$smBinary = Join-Path $LocalReleases 'distill-sm-bin'
$smNotices = Join-Path $LocalReleases 'distill-sm-notices.txt'
$transient = @($bundle, $buildScript, $smBinary, $smNotices, $smFolder)

Push-Location $LocalReleases
try {
    $branch = "release-$($commit.Substring(0, 10))"
    & git -C $RepositoryPath branch -f $branch $commit | Out-Null
    try {
        & git -C $RepositoryPath bundle create $bundle $branch 2>$null | Out-Null
    }
    finally {
        & git -C $RepositoryPath branch -D $branch | Out-Null
    }

    # build-release.sh comes from the commit that is built, so the script, its pins and the source belong together.
    $scriptLines = & git -C $RepositoryPath show "${commit}:deploy/build-release.sh"
    [IO.File]::WriteAllText($buildScript, (($scriptLines -join "`n") + "`n"), [Text.UTF8Encoding]::new($false))
    $sendFiles = @('distill.bundle', 'build-release.sh')
    $buildArguments = "$RunnerWork $RunnerWork/in/distill.bundle $commit"

    # The Signal helper comes prebuilt from the sm-build release (a draft is enough) named in deploy/distill-sm.pin of this commit;
    # a commit from before that pin builds as before, without it.
    if (& git -C $RepositoryPath ls-tree --name-only $commit deploy/distill-sm.pin) {
        $smPin = @{}
        & git -C $RepositoryPath show "${commit}:deploy/distill-sm.pin" | ForEach-Object {
            $fields = $_.Trim() -split '\s+'
            if ($fields.Count -eq 2) {
                if ($smPin.ContainsKey($fields[0])) { throw "deploy/distill-sm.pin names $($fields[0]) twice." }
                $smPin[$fields[0]] = $fields[1]
            }
        }
        if ($smPin['tag'] -cnotmatch '^distill-sm-v\d{4}\.\d{2}\.\d+$' -or $smPin['sha256'] -cnotmatch '^[0-9a-f]{64}$' -or
            $smPin['notices-sha256'] -cnotmatch '^[0-9a-f]{64}$') {
            throw 'deploy/distill-sm.pin needs tag, sha256 and notices-sha256.'
        }
        Remove-Item -LiteralPath $smFolder -Recurse -Force -ErrorAction SilentlyContinue
        New-Item -ItemType Directory -Force -Path $smFolder | Out-Null
        $smFiles = [ordered]@{ 'distill-sm-linux-amd64' = $smPin['sha256']; 'THIRD-PARTY-NOTICES.txt' = $smPin['notices-sha256'] }
        foreach ($name in $smFiles.Keys) {
            & gh release download $smPin['tag'] --repo $SmRepository --pattern $name --dir $smFolder
            $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $smFolder $name)).Hash.ToLowerInvariant()
            if ($hash -cne $smFiles[$name]) { throw "$name of $($smPin['tag']) differs from deploy/distill-sm.pin." }
        }
        Copy-Item -LiteralPath (Join-Path $smFolder 'distill-sm-linux-amd64') -Destination $smBinary -Force
        Copy-Item -LiteralPath (Join-Path $smFolder 'THIRD-PARTY-NOTICES.txt') -Destination $smNotices -Force
        $sendFiles += @('distill-sm-bin', 'distill-sm-notices.txt')
        $buildArguments += " $RunnerWork/in/distill-sm-bin $RunnerWork/in/distill-sm-notices.txt"
    }

    Invoke-Remote $RunnerHost $RunnerKey "mkdir -p $RunnerWork/in"
    Copy-ToRemote $RunnerHost $RunnerKey $sendFiles "$RunnerWork/in"
    $buildOutput = Invoke-Remote $RunnerHost $RunnerKey "flock -o $RunnerLock bash $RunnerWork/in/build-release.sh $buildArguments"
    $buildOutput | Where-Object { $_ -notmatch '^RELEASE_FILE=' } | ForEach-Object { Write-Host $_ }
    $remoteArchive = ($buildOutput | Where-Object { $_ -match '^RELEASE_FILE=' } | Select-Object -Last 1) -replace '^RELEASE_FILE=', ''
    if (-not $remoteArchive) { throw 'The runner reported no release file.' }

    $archiveName = Split-Path $remoteArchive -Leaf
    if ($archiveName -cnotmatch '^distill-\d{8}-\d{6}-[0-9a-f]{10}\.tar\.gz$' -or $remoteArchive -cne "$RunnerWork/out/$archiveName") {
        throw 'The runner reported an unexpected release file name.'
    }
    if (-not $archiveName.EndsWith("-$($commit.Substring(0, 10)).tar.gz", [StringComparison]::Ordinal)) {
        throw 'The release file of the runner names another commit.'
    }
    & $scp @sshOptions -q -i $RunnerKey -- "${RunnerHost}:$remoteArchive" "${RunnerHost}:$remoteArchive.sha256" .
    $localArchive = Join-Path $LocalReleases $archiveName
    $expected = ((Get-Content "$localArchive.sha256" -Raw).Trim() -split '\s+')[0]
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $localArchive).Hash.ToLowerInvariant()
    if ($expected -ne $actual) { throw "SHA-256 of $archiveName differs after the download from the runner." }
    $releaseFacts = & (Join-Path $env:SystemRoot 'System32\tar.exe') -xOzf $archiveName "$($archiveName -replace '\.tar\.gz$', '')/RELEASE"
    $builtCommit = ($releaseFacts | Where-Object { $_ -match '^commit ' } | Select-Object -First 1) -replace '^commit ', ''
    if ($builtCommit -cne $commit) { throw 'RELEASE in the archive names another commit than the one that was sent to the runner.' }
    Write-Host "Release archive: $localArchive"

    if (-not $SkipInstall) {
        Invoke-Remote $ServerHost $ServerKey 'install -d -m 0700 /root/distill-incoming'
        Copy-ToRemote $ServerHost $ServerKey @($archiveName, "$archiveName.sha256") '/root/distill-incoming'
        $hideLink = if ($HideSetupLink) { 'DISTILL_HIDE_SETUP_LINK=1 ' } else { '' }
        Invoke-Remote $ServerHost $ServerKey "$hideLink/usr/local/sbin/distill-install-release /root/distill-incoming/$archiveName"
    }
}
finally {
    Pop-Location
    Remove-Item -LiteralPath $transient -Recurse -Force -ErrorAction SilentlyContinue
}

Get-ChildItem -LiteralPath $LocalReleases -Filter 'distill-*.tar.gz' | Sort-Object LastWriteTime -Descending |
    Select-Object -Skip 3 | ForEach-Object { Remove-Item -LiteralPath $_.FullName, "$($_.FullName).sha256" -Force -ErrorAction SilentlyContinue }
