# distill-sm

The Distill helper for the Signal network (`cmd/distill-sm`, contract lines on stdin and stdout) and `cmd/sm-probe`, the
build probe it grew out of. The probe proves that signalmeow (mautrix-signal) and its native part `libsignal_ffi` build, link
and run on windows/amd64, windows/arm64, linux/amd64 and linux/arm64, and whether two builds of the same inputs give the same
bytes; it never links an account, registers, receives or sends a message. CI builds both binaries on every target. The full
description of the helper (what it tells you, guard, tripwire) follows in the next README revision.

Not affiliated with, endorsed by or sponsored by Signal or Signal Messenger LLC.

## Modes of sm-probe

- `sm-probe --self-test`: offline. Calls into `libsignal_ffi` (identity key, signature and verification, key agreement,
  AES-256-GCM-SIV round trip, the provisioning cipher's key) and prints `libsignal <version>` and `self-test ok`. CI runs it on
  every target.
- `sm-probe --provisioning-check`: opens the provisioning websocket of the public server, waits for the device-link URL and
  stops. It prints only `sgnl://linkdevice? ok`, never the URL itself; no store exists, so nothing can be linked. CI runs it only
  on manual dispatch with the input `provisioning_check`.
- No argument or both flags: usage, exit code 2.

## Why a module of its own

`sm/` has its own `go.mod`, so `go test ./...`, `go vet ./...` and staticcheck of the WhatsApp helper never need `libsignal_ffi`,
and the licence list of the helpers (`scripts/generate-third-party-licences.mjs`, `go list -deps ./cmd/...`) stays unchanged.
`helpers-ci.yml` still triggers on `sm/` and still covers it in two ways: `gofmt -l .` and the guard's own-tree scan
(`TestTheOwnTreeHasNoNativeCode`: no `import "C"`, C, assembly or `.syso` file under `Klacks.Distill.Helpers/`) both read the
whole folder. `TestNoReplaceOfALibraryModule` reads `sm/go.mod` too. The call guard (allow-list, imports, interfaces) loads
only `core`, `wa` and `cmd`; covering the helper's code is part of the helper plan.

## Build

Workflow `.github/workflows/sm-build.yml` (manual only): a check job (gofmt, `go mod verify`, the pins below agree with
`go.mod` and with the libsignal submodule of mautrix-signal), then each target built twice on a native runner in the same fixed
root (`C:\dsm`, `/opt/dsm`). Every build job, after `libsignal_ffi.a` exists and before the Go programs are built, runs
`go vet ./...` and `go test ./...` (`-race` on Linux only) in `sm/` with cgo for the runner's own target; `./...` includes
`guard/`, the Signal guard (the script fails if it does not). Then it builds `distill-sm[.exe]` (`./cmd/distill-sm`) and
`sm-probe[.exe]` (`./cmd/sm-probe`), checks the helper's build info (no `github.com/mattn/go-sqlite3`, `vcs.modified=false`,
`vcs.time` present), starts the helper once (the `shutdown` line in, `hello` with network `signal` and `bye` out, exit 0; `scripts/smoke.sh`,
`scripts/smoke.ps1`) and runs the probe's offline self-test. The last job compares the sha256 of `libsignal_ffi.a`, of
`distill-sm` and of `sm-probe`. A differing binary fails the run; a differing `libsignal_ffi.a` with identical binaries is a
warning. Only the hashes are kept (7 days); binaries are not uploaded until the notices exist, nothing is published.

`distill-sm` is built with `-buildvcs` so that its `builtUtc` is the commit time (the shallow checkout is enough). The scripts
refuse a dirty tree for that build (at the start and again after the tests), because `vcs.modified` would otherwise differ between replicas. `sm-probe` never embeds
VCS data. For a local loop on a drive where git is slow (WSL on `/mnt/c`) pass `false` as the last argument; `builtUtc` is then
1970-01-01.

The recipe is in `scripts/` and runs the same way by hand:

```
pwsh -File scripts/build-windows.ps1 -Arch amd64|arm64 [-Root C:\dsm] [-BuildVcs true|false]
bash scripts/build-linux.sh amd64|arm64 [/opt/dsm] [true|false]
```

Windows: Rust host and target `<arch>-pc-windows-gnullvm` (no MSVC), llvm-mingw as C/C++ compiler and linker, CMake and Ninja
for BoringSSL, protoc, `libclang.dll` from the PyPI libclang wheel for bindgen, nasm on x64 (a native x64 build keeps BoringSSL's
assembly; BoringSSL's FindThreads would pass `-pthread` to nasm, which reads it as a pre-include file, so a generated CMake
toolchain file presets `CMAKE_HAVE_LIBC_PTHREAD`; it also passes `--reproducible`, without which nasm writes a timestamp into
every object). `cflags.go` of libsignalgo hard-codes `-ldl -lz -lstdc++`; empty archives satisfy them, and libc++, libunwind and
winpthread are linked statically, so the exe needs only Windows system DLLs. Linux: the standard path (gcc, Ubuntu packages for
clang/libclang, CMake, Ninja and zlib, protoc from its release; protobuf-parse finds protoc only on `PATH`).

## Pins (`scripts/pins.txt`)

- mautrix-signal `febc9a661a626a98cfcb4c76171cbd1e4830a7bf` (Go module `v0.2611.1-0.20261127142423-febc9a661a62` from the Go
  proxy, checked against sum.golang.org, no `replace`); its submodule pins libsignal `904c8dc8216073b078a5f2f5090e3da8382e6a92`
  (`v0.106.1`), which the scripts clone directly.
- Rust 1.98.1 from libsignal's `rust-toolchain` file (the scripts fail if it differs from `pins.txt`), installed by a pinned
  rustup-init 1.29.3; boring `signal-v5.3.0` through libsignal's `Cargo.lock` (`--locked`).
- Go 1.27.4 (`toolchain` in `go.mod`, `GOTOOLCHAIN=local`).
- llvm-mingw 20261202, CMake 4.5.1, Ninja 1.13.2, protoc 36.2, libclang 18.1.1 (wheel), nasm 3.01. Every download is checked
  against a sha256 in `pins.txt`. nasm publishes no digest; its value is a trust-on-first-use pin computed on 2026-12-05.
- All GitHub actions are pinned by commit SHA.

## Licence and notices

AGPL-3.0-only. libsignal is AGPL-3.0-only, mautrix-signal AGPL-3.0-or-later (its licence exceptions cover only Beeper and
Element). Anyone who distributes a binary must offer the complete corresponding source, including these scripts and pins.

Notices that a distributed binary still needs (not yet collected): BoringSSL (Apache-2.0 and its other licences, `LICENSE` of
the boring `signal-v5.3.0` checkout), LLVM libc++ and libunwind (Apache-2.0 WITH LLVM-exception, from llvm-mingw), winpthreads
and the mingw-w64 runtime (licence still to verify), and the Go modules of `go.mod`.
