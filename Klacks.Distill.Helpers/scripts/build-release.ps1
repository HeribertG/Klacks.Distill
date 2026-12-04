# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Builds distill-wa for four targets from a clean commit, twice in separate folders, and refuses differing hashes.
# The CI job "release build hash" builds linux/amd64 with exactly the same flags and environment; its sha256sum must equal the
# distill-wa-linux-amd64 line of MANIFEST.txt for the same commit.
param([string]$OutDir = (Join-Path $PSScriptRoot '..\dist'))
$ErrorActionPreference = 'Stop'
$env:GOTOOLCHAIN = 'local'; $env:CGO_ENABLED = '0'; $env:GOFLAGS = ''; $env:GOAMD64 = 'v1'; $env:GOARM64 = 'v8.0'
Set-Location (Join-Path $PSScriptRoot '..')
$OutDir = [IO.Path]::GetFullPath($OutDir)
if (git status --porcelain) { throw 'working tree not clean: builtUtc and vcs.modified would lie' }
pwsh scripts\check.ps1; if ($LASTEXITCODE) { throw 'checks failed' }
go test -count=1 ./guard/; if ($LASTEXITCODE) { throw 'guard failed' }
$commit = git rev-parse HEAD
$targets = @('windows/amd64', 'windows/arm64', 'linux/amd64', 'linux/arm64')
$manifest = @()
New-Item -ItemType Directory -Force $OutDir | Out-Null
Get-ChildItem $OutDir -Filter 'distill-wa-*' -ErrorAction SilentlyContinue | Remove-Item -Force
try {
  foreach ($t in $targets) {
    $os, $arch = $t.Split('/')
    $env:GOOS = $os; $env:GOARCH = $arch
    $name = "distill-wa-$os-$arch" + ($(if ($os -eq 'windows') { '.exe' } else { '' }))
    $hashes = foreach ($round in 1, 2) {
      $dir = Join-Path $OutDir "round$round"; New-Item -ItemType Directory -Force $dir | Out-Null
      go build -trimpath -buildvcs=true -ldflags='-s -w -buildid=' -o (Join-Path $dir $name) ./cmd/distill-wa
      if ($LASTEXITCODE) { throw "build $t failed" }
      (Get-FileHash (Join-Path $dir $name) -Algorithm SHA256).Hash
    }
    if ($hashes[0] -ne $hashes[1]) { throw "$t is not reproducible" }
    Move-Item -Force (Join-Path $OutDir "round1\$name") (Join-Path $OutDir $name)
    $manifest += "$($hashes[0])  $name"
  }
} finally {
  Remove-Item Env:GOOS, Env:GOARCH -ErrorAction SilentlyContinue
}
Remove-Item -Recurse -Force (Join-Path $OutDir 'round1'), (Join-Path $OutDir 'round2')
$wm = (go list -m -f '{{.Version}}' go.mau.fi/whatsmeow)
$lines = @("commit $commit", 'contract 1.0', "whatsmeow $wm", "go $(go env GOVERSION)", 'GOAMD64 v1', 'GOARM64 v8.0') + $manifest
[IO.File]::WriteAllText((Join-Path $OutDir 'MANIFEST.txt'), (($lines -join "`n") + "`n"))
