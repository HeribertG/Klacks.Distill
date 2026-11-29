# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Runs vet, staticcheck and the tests of the root module. -race only where the platform supports it (not windows/arm64).
$ErrorActionPreference = 'Stop'
$env:GOTOOLCHAIN = 'local'
Set-Location (Join-Path $PSScriptRoot '..')
go vet ./...; if ($LASTEXITCODE) { exit 1 }
go tool staticcheck ./...; if ($LASTEXITCODE) { exit 1 }
$arch = go env GOARCH; $os = go env GOOS
if ($os -eq 'windows' -and $arch -eq 'arm64') { go test ./... } else { go test -race ./... }
if ($LASTEXITCODE) { exit 1 }
