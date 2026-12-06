# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
Builds distill-sm (the helper) and sm-probe (the offline probe) for windows/amd64 or windows/arm64 natively (host == target):
libsignal_ffi.a with Rust (gnullvm host, llvm-mingw, no MSVC), then vet, tests and the guard against it, then both Go programs
with cgo, then the probe's offline self-test.
.PARAMETER Arch
Target and host architecture: amd64 or arm64. Must match the machine.
.PARAMETER Root
Fixed absolute build root. Every path that can reach an output (sources, CARGO_HOME, target dir, toolchains, Go caches) lives
under it, so two builds in the same root are comparable byte for byte. Must not exist or be empty.
.PARAMETER BuildVcs
true (default) or false: embed the git commit, its time and the dirty flag in distill-sm (-buildvcs). The helper's builtUtc is
the commit time, so a build for use needs true and a clean tree (the script refuses a dirty one). false is for a local loop
where git is slow; builtUtc is then 1970-01-01. sm-probe never embeds it.
#>
param(
    [Parameter(Mandatory)][ValidateSet('amd64', 'arm64')][string]$Arch,
    [string]$Root = 'C:\dsm',
    [ValidateSet('true', 'false')][string]$BuildVcs = 'true'
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$SmDir = Split-Path -Parent $PSScriptRoot
$Pins = @{}
foreach ($line in Get-Content (Join-Path $PSScriptRoot 'pins.txt')) {
    if ($line -match '^\s*(#|$)') { continue }
    $parts = $line -split '\s+'
    $Pins[$parts[0]] = [pscustomobject]@{ Value = $parts[1]; Url = $(if ($parts.Count -gt 2) { $parts[2] } else { $null }) }
}

$hostArch = if ([Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64') { 'arm64' } else { 'amd64' }
if ($hostArch -ne $Arch) { throw "native build only: host is $hostArch, target is $Arch" }
if ($Arch -eq 'arm64') { $RustArch = 'aarch64'; $MingwArch = 'aarch64' } else { $RustArch = 'x86_64'; $MingwArch = 'x86_64' }
$Triple = "$RustArch-pc-windows-gnullvm"
$Mingw = "$MingwArch-w64-mingw32"
$TripleUnderscore = $Triple.Replace('-', '_')
$TripleUpper = $TripleUnderscore.ToUpper()

function Assert-CleanTree([string]$When) {
    if ($BuildVcs -ne 'true') { return }
    $dirty = git -C $SmDir status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'git status failed' }
    if ($dirty) { throw "working tree not clean ($When): vcs.modified would lie; pass -BuildVcs false for a local build`n$($dirty -join "`n")" }
}
Assert-CleanTree 'checkout is dirty'

if ((Test-Path $Root) -and (Get-ChildItem -Force $Root | Select-Object -First 1)) { throw "build root $Root is not empty" }
$Dirs = @{}
foreach ($d in 'dl', 'tc', 'src', 'cargo', 'rustup', 'target', 'gomod', 'gocache', 'stub', 'out') {
    $Dirs[$d] = Join-Path $Root $d
    New-Item -ItemType Directory -Force $Dirs[$d] | Out-Null
}
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-PinnedFile([string]$Name) {
    $pin = $Pins[$Name]
    if (-not $pin -or -not $pin.Url) { throw "no download pin $Name" }
    $file = Join-Path $Dirs.dl ([IO.Path]::GetFileName(([Uri]$pin.Url).AbsolutePath))
    & curl.exe -fsSL --retry 3 -o $file $pin.Url
    if ($LASTEXITCODE -ne 0) { throw "download failed: $($pin.Url)" }
    $actual = (Get-FileHash -Algorithm SHA256 $file).Hash.ToLowerInvariant()
    if ($actual -ne $pin.Value) { throw "sha256 mismatch for $Name`: got $actual, pinned $($pin.Value)" }
    Write-Host "verified $Name $actual"
    return $file
}

function Expand-PinnedZip([string]$Name) {
    $dest = Join-Path $Dirs.tc $Name
    [IO.Compression.ZipFile]::ExtractToDirectory((Get-PinnedFile $Name), $dest)
    return $dest
}

$Llvm = Get-ChildItem -Directory (Expand-PinnedZip "llvm-mingw_$Arch") | Select-Object -First 1 -ExpandProperty FullName
$CMakeBin = Join-Path (Get-ChildItem -Directory (Expand-PinnedZip "cmake_$Arch") | Select-Object -First 1 -ExpandProperty FullName) 'bin'
$NinjaDir = Expand-PinnedZip "ninja_$Arch"
$ProtocDir = Expand-PinnedZip 'protoc_windows'
$LibclangDir = Split-Path -Parent (Get-ChildItem -Recurse -File (Expand-PinnedZip "libclang_$Arch") -Filter 'libclang.dll' | Select-Object -First 1 -ExpandProperty FullName)
$PathParts = @((Join-Path $Dirs.cargo 'bin'), (Join-Path $Llvm 'bin'), $CMakeBin, $NinjaDir, (Join-Path $ProtocDir 'bin'))
if ($Arch -eq 'amd64') {
    # Native x64 build: boring-sys keeps BoringSSL's assembly, which CMake assembles with nasm on Windows.
    $PathParts += (Get-ChildItem -Directory (Expand-PinnedZip 'nasm_amd64') | Select-Object -First 1 -ExpandProperty FullName)
}
$env:PATH = (@($PathParts) + $env:PATH) -join ';'
Remove-Item Env:MSYSTEM -ErrorAction SilentlyContinue

$env:RUSTUP_HOME = $Dirs.rustup
$env:CARGO_HOME = $Dirs.cargo
$rustupInit = Get-PinnedFile "rustup_$RustArch-pc-windows-msvc"
& $rustupInit -y --no-modify-path --profile minimal --default-toolchain none --default-host $Triple
if ($LASTEXITCODE -ne 0) { throw 'rustup-init failed' }

$Src = Join-Path $Dirs.src 'libsignal'
$commit = $Pins.libsignal_commit.Value
git init -q $Src
if ($LASTEXITCODE -ne 0) { throw 'git init failed' }
git -C $Src config core.autocrlf false
git -C $Src fetch -q --depth 1 https://github.com/signalapp/libsignal.git $commit
if ($LASTEXITCODE -ne 0) { throw 'fetching libsignal failed' }
git -C $Src checkout -q --detach FETCH_HEAD
if ((git -C $Src rev-parse HEAD) -ne $commit) { throw "libsignal is not at $commit" }
$toolchain = (Get-Content (Join-Path $Src 'rust-toolchain') -Raw).Trim()
if ($toolchain -ne $Pins.rust_version.Value) { throw "libsignal wants Rust $toolchain, pins.txt says $($Pins.rust_version.Value)" }
rustup toolchain install $toolchain --profile minimal
if ($LASTEXITCODE -ne 0) { throw 'rustup toolchain install failed' }

$RootFwd = $Root.Replace('\', '/')
$remap = @("--remap-path-prefix=$Root=/b", "--remap-path-prefix=$RootFwd=/b")
$prefixMap = "-ffile-prefix-map=$Root=/b -ffile-prefix-map=$RootFwd=/b"
$clangVersion = Get-ChildItem -Directory (Join-Path $Llvm 'lib\clang') | Select-Object -First 1 -ExpandProperty Name
$LlvmFwd = $Llvm.Replace('\', '/')

$env:PROTOC = Join-Path $ProtocDir 'bin\protoc.exe'
$env:LIBCLANG_PATH = $LibclangDir
Set-Item "Env:BINDGEN_EXTRA_CLANG_ARGS_$TripleUnderscore" "--target=$Mingw -isystem $LlvmFwd/lib/clang/$clangVersion/include -isystem $LlvmFwd/include"
$env:CMAKE_GENERATOR = 'Ninja'
if ($Arch -eq 'amd64') {
    # FindThreads in BoringSSL's CMake would add -pthread to every language, nasm included (nasm reads it as -p thread, a
    # pre-include file, and fails). Presetting the cached probe result makes Threads need no flag; winpthread is linked by
    # the Go step. boring-sys and cmake-rs read CMAKE_TOOLCHAIN_FILE_<target>.
    $toolchainFile = Join-Path $Dirs.tc 'mingw-threads.cmake'
    @(
        "set(CMAKE_C_COMPILER $Mingw-clang)"
        "set(CMAKE_CXX_COMPILER $Mingw-clang++)"
        'set(CMAKE_HAVE_LIBC_PTHREAD 1 CACHE INTERNAL "pthread functions come from winpthread without -pthread")'
        'set(CMAKE_ASM_NASM_FLAGS_INIT "--reproducible")'
    ) | Set-Content -Encoding ascii $toolchainFile
    Set-Item "Env:CMAKE_TOOLCHAIN_FILE_$TripleUnderscore" $toolchainFile.Replace('\', '/')
}
$env:RUSTC_WRAPPER = ''
$env:SOURCE_DATE_EPOCH = $Pins.source_date_epoch.Value
$env:CARGO_TARGET_DIR = $Dirs.target
$env:CARGO_INCREMENTAL = '0'
$env:RUSTFLAGS = (@('-Ctarget-feature=-crt-static', '--print=native-static-libs') + $remap) -join ' '
Set-Item "Env:CC_$TripleUnderscore" "$Mingw-clang"
Set-Item "Env:CXX_$TripleUnderscore" "$Mingw-clang++"
Set-Item "Env:AR_$TripleUnderscore" 'llvm-ar'
Set-Item "Env:CFLAGS_$TripleUnderscore" $prefixMap
Set-Item "Env:CXXFLAGS_$TripleUnderscore" $prefixMap
Set-Item "Env:CARGO_TARGET_${TripleUpper}_LINKER" "$Mingw-clang"

$sw = [Diagnostics.Stopwatch]::StartNew()
Push-Location $Src
try {
    cargo build -p libsignal-ffi --release --locked --target $Triple
    if ($LASTEXITCODE -ne 0) { throw "cargo build failed ($LASTEXITCODE)" }
} finally { Pop-Location }
$rustSeconds = [int]$sw.Elapsed.TotalSeconds
$LibDir = Join-Path $Dirs.target "$Triple\release"
$Ffi = Join-Path $LibDir 'libsignal_ffi.a'
if (-not (Test-Path $Ffi)) { throw "missing $Ffi" }
$members = & llvm-ar t $Ffi
Write-Host "libsignal_ffi.a: $(@($members | Where-Object { $_ -like '*.asm.obj' }).Count) nasm objects, $(@($members | Where-Object { $_ -like '*.S.obj' }).Count) GNU assembler objects"

# cflags.go of libsignalgo hard-codes -ldl -lz -lstdc++, which llvm-mingw does not ship: empty archives satisfy the flags.
# libz-sys is not in the ffi dependency graph and libc++ replaces libstdc++ (linked statically below).
foreach ($n in 'dl', 'z', 'stdc++') {
    & llvm-ar rcsD (Join-Path $Dirs.stub "lib$n.a")
    if ($LASTEXITCODE -ne 0) { throw 'llvm-ar failed' }
}

$goToolchain = (Select-String -Path (Join-Path $SmDir 'go.mod') -Pattern '^toolchain (\S+)').Matches[0].Groups[1].Value
$env:GOTOOLCHAIN = 'local'
$goVersion = (go env GOVERSION)
if ($goVersion -ne $goToolchain) { throw "Go is $goVersion, go.mod wants $goToolchain" }
$env:GOMODCACHE = $Dirs.gomod
$env:GOCACHE = $Dirs.gocache
$env:GOFLAGS = '-mod=readonly'
$env:CGO_ENABLED = '1'
$env:GOOS = 'windows'
$env:GOARCH = $Arch
$env:CC = "$Mingw-clang"
$env:CXX = "$Mingw-clang++"
$env:CGO_CFLAGS = "-O2 $prefixMap"
# Static libc++/libunwind/winpthread (-l:name.a), else the exe needs libc++.dll; BoringSSL uses pthreads under mingw.
$env:CGO_LDFLAGS = "-L$LibDir -L$($Dirs.stub) -l:libc++.a -l:libunwind.a -l:libwinpthread.a -ldbghelp -lws2_32 -lbcrypt -lntdll -luserenv -ladvapi32 -lkernel32 -lcrypt32 -lsecur32 -lncrypt -liphlpapi -lole32 -loleaut32 -lsynchronization"
$Exe = Join-Path $Dirs.out 'distill-sm.exe'
$Probe = Join-Path $Dirs.out 'sm-probe.exe'
Push-Location $SmDir
try {
    go mod download
    if ($LASTEXITCODE -ne 0) { throw 'go mod download failed' }
    go mod verify
    if ($LASTEXITCODE -ne 0) { throw 'go mod verify failed' }
    go vet ./...
    if ($LASTEXITCODE -ne 0) { throw 'go vet failed' }
    # ./... includes ./guard (the Signal guard of E7, type-checked with cgo for this runner's own target).
    if ((go list ./...) -notcontains 'github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/guard') { throw 'the guard package is not part of ./...' }
    go test -count=1 ./...
    if ($LASTEXITCODE -ne 0) { throw "go test failed ($LASTEXITCODE)" }
    Assert-CleanTree 'vet or tests left files'
    $ldflags = '-s -w -buildid= -extldflags=-Wl,--no-insert-timestamp'
    go build -trimpath "-buildvcs=$BuildVcs" -ldflags $ldflags -o $Exe ./cmd/distill-sm
    if ($LASTEXITCODE -ne 0) { throw "go build distill-sm failed ($LASTEXITCODE)" }
    go build -trimpath -buildvcs=false -ldflags $ldflags -o $Probe ./cmd/sm-probe
    if ($LASTEXITCODE -ne 0) { throw "go build sm-probe failed ($LASTEXITCODE)" }
} finally { Pop-Location }

$selfTest = & $Probe --self-test
if ($LASTEXITCODE -ne 0) { throw "self-test failed ($LASTEXITCODE)" }
$selfTest | Write-Host
if ($selfTest -notcontains "libsignal $($Pins.libsignal_version.Value)") { throw "self-test does not report libsignal $($Pins.libsignal_version.Value)" }

$ffiHash = (Get-FileHash -Algorithm SHA256 $Ffi).Hash.ToLowerInvariant()
$binHash = (Get-FileHash -Algorithm SHA256 $Exe).Hash.ToLowerInvariant()
$probeHash = (Get-FileHash -Algorithm SHA256 $Probe).Hash.ToLowerInvariant()
@(
    "target=windows-$Arch"
    "ffi_sha256=$ffiHash"
    "ffi_size=$((Get-Item $Ffi).Length)"
    "bin_sha256=$binHash"
    "bin_size=$((Get-Item $Exe).Length)"
    "probe_sha256=$probeHash"
    "probe_size=$((Get-Item $Probe).Length)"
    "rust_seconds=$rustSeconds"
) | Set-Content -Encoding ascii (Join-Path $Dirs.out 'hashes.txt')
Get-Content (Join-Path $Dirs.out 'hashes.txt') | Write-Host
