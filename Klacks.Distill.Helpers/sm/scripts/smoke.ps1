# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
Starts the built distill-sm.exe, sends the shutdown line of the contract and expects exactly hello (network signal) and bye on
stdout and exit code 0. Nothing is linked, nothing leaves the machine: the helper does not touch the network before a command.
.PARAMETER Exe
Path of the distill-sm binary.
#>
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'

$info = [Diagnostics.ProcessStartInfo]::new((Resolve-Path $Exe).Path)
$info.RedirectStandardInput = $true
$info.RedirectStandardOutput = $true
$info.RedirectStandardError = $true
$info.UseShellExecute = $false
# Exact bytes: UTF-8 without BOM and a bare LF, which a pwsh pipe into a native command would not guarantee.
$info.StandardInputEncoding = [Text.UTF8Encoding]::new($false)
$process = [Diagnostics.Process]::Start($info)
$stdout = $process.StandardOutput.ReadToEndAsync()
$stderr = $process.StandardError.ReadToEndAsync()
$process.StandardInput.Write("{`"t`":`"shutdown`"}`n")
$process.StandardInput.Close()
if (-not $process.WaitForExit(60000)) { $process.Kill($true); throw 'smoke: the helper did not end within 60 s' }
$process.WaitForExit()
$out = $stdout.Result
$code = $process.ExitCode
Write-Host "exit code $code"
Write-Host 'stdout:'
Write-Host $out
Write-Host "stderr: $($stderr.Result.Length) chars"

if ($code -ne 0) { throw "smoke: exit code $code, expected 0" }
$lines = @($out -split "`r?`n" | Where-Object { $_ -ne '' })
if ($lines.Count -ne 2) { throw 'smoke: expected exactly two stdout lines' }
$hello = $lines[0] | ConvertFrom-Json
if ($hello.t -ne 'hello') { throw 'smoke: first line is not hello' }
if ($hello.network -ne 'signal') { throw 'smoke: hello does not report network signal' }
if ($lines[1] -ne '{"t":"bye"}') { throw 'smoke: second line is not bye' }
Write-Host 'smoke ok'
