# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Checks the result of scripts/build-release.ps1 in dist\ against the commit that is checked out: the manifest, the hash of every
# binary, the build settings recorded in each binary, the library pin, and (on a Windows ARM64 host) the start probe.
# Run it after the build, at the same commit. It changes nothing and exits 1 on the first group of failures.
param([string]$OutDir = (Join-Path $PSScriptRoot '..\dist'))
$ErrorActionPreference = 'Stop'
$env:GOTOOLCHAIN = 'local'; $env:GOFLAGS = ''
Set-Location (Join-Path $PSScriptRoot '..')
$OutDir = [IO.Path]::GetFullPath($OutDir)
$failures = New-Object System.Collections.Generic.List[string]
function Fail([string]$text) { $failures.Add($text) }

$head = (git rev-parse HEAD).Trim()
$pin = (go list -m -f '{{.Version}}' go.mau.fi/whatsmeow).Trim()
$names = @('distill-wa-windows-amd64.exe', 'distill-wa-windows-arm64.exe', 'distill-wa-linux-amd64', 'distill-wa-linux-arm64')

$manifestPath = Join-Path $OutDir 'MANIFEST.txt'
if (-not (Test-Path $manifestPath)) {
  Fail "no ${manifestPath}: run scripts\build-release.ps1 first"
} else {
  $lines = Get-Content $manifestPath
  if ($lines -notcontains "commit $head") { Fail "manifest is not for the checked-out commit $head" }
  if ($lines -notcontains "whatsmeow $pin") { Fail "manifest does not name whatsmeow $pin" }
  $hashLines = @($lines | Where-Object { $_ -match '^[0-9A-F]{64}  \S+$' })
  if ($hashLines.Count -ne 4) { Fail "manifest has $($hashLines.Count) uppercase SHA-256 lines, want 4" }
  foreach ($name in $names) {
    $path = Join-Path $OutDir $name
    $line = $hashLines | Where-Object { $_.EndsWith("  $name") }
    if (-not $line) { Fail "manifest has no line for $name"; continue }
    if (-not (Test-Path $path)) { Fail "$name is missing"; continue }
    $actual = (Get-FileHash $path -Algorithm SHA256).Hash
    if ($line -ne "$actual  $name") { Fail "$name hashes to $actual, manifest says $line" }
    $info = (go version -m $path) -join "`n"
    foreach ($want in @("`tbuild`tvcs.modified=false", "`tbuild`tvcs.revision=$head", "`tbuild`t-trimpath=true", "`tbuild`tCGO_ENABLED=0", "`tbuild`t-ldflags=`"-s -w -buildid=`"", "`tdep`tgo.mau.fi/whatsmeow`t$pin")) {
      if (-not $info.Contains($want)) { Fail "$name build info lacks: $($want.Replace("`t", ' '))" }
    }
    if ($info.Contains('mattn/go-sqlite3')) { Fail "$name links github.com/mattn/go-sqlite3 (cgo SQLite)" }
    if ($name -match 'amd64' -and -not $info.Contains("`tbuild`tGOAMD64=v1")) { Fail "$name was not built with GOAMD64=v1" }
    if ($name -match 'arm64' -and -not $info.Contains("`tbuild`tGOARM64=v8.0")) { Fail "$name was not built with GOARM64=v8.0" }
  }
}

if ($IsWindows -and $env:PROCESSOR_ARCHITECTURE -eq 'ARM64') {
  $exe = Join-Path $OutDir 'distill-wa-windows-arm64.exe'
  if (Test-Path $exe) {
    $psi = New-Object System.Diagnostics.ProcessStartInfo $exe
    $psi.RedirectStandardInput = $true; $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true
    $psi.UseShellExecute = $false
    try {
      $proc = [System.Diagnostics.Process]::Start($psi)
      $proc.StandardInput.WriteLine('{"t":"shutdown"}'); $proc.StandardInput.Close()
      $stdout = $proc.StandardOutput.ReadToEndAsync()
      if (-not $proc.WaitForExit(15000)) { $proc.Kill(); Fail 'probe: the helper did not end within 15 s after shutdown' }
      else {
        $out = @($stdout.Result -split "`r?`n" | Where-Object { $_ })
        $builtWant = (git log -1 --format=%cI | ForEach-Object { [DateTimeOffset]::Parse($_).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'") })
        $hello = $out[0] | ConvertFrom-Json
        if ($hello.t -ne 'hello') { Fail "probe: first line is not hello: $($out[0])" }
        elseif ($hello.builtUtc -ne $builtWant) { Fail "probe: builtUtc $($hello.builtUtc), commit time is $builtWant" }
        if ($out.Count -lt 2 -or ($out[1] | ConvertFrom-Json).t -ne 'bye') { Fail "probe: second line is not bye: $($out -join ' | ')" }
        if ($proc.ExitCode -ne 0) { Fail "probe: exit code $($proc.ExitCode), want 0" }
      }
    } catch {
      Fail "probe could not run the binary (Smart App Control or antivirus may block an unsigned file; never work around it): $($_.Exception.Message)"
    }
  }
}

if ($failures.Count) { $failures | ForEach-Object { Write-Host "FAIL: $_" }; exit 1 }
Write-Host "build-release_test: all checks passed for commit $head"
