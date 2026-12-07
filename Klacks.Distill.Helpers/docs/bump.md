# Updating the helpers

Signal stops serving a linked device whose library is too old after about 90 days; Distill flags a Signal helper from day 60
and a WhatsApp helper from day 21. Update both helpers at least once a month. The workflow `helpers-bump-report` runs on the
first of every month, lists what is newer and fails (GitHub then mails the owner) when an update is due. It changes nothing.

Work in a worktree of `Klacks.Distill`, never in the live checkout. Each block ends with the checks named in it; push only
when they are green.

## WhatsApp helper (`distill-wa`, whatsmeow)

1. `go get go.mau.fi/whatsmeow@latest`, then `go mod tidy` in `Klacks.Distill.Helpers`.
2. Run `scripts\check.ps1`: the guard compares every assignment to a library field with its allow-lists
   (`guard/allowlist.go`); a new field or value needs a review, never a blanket entry.
3. `scripts\build-release_test.ps1` reads the whatsmeow version from `go.mod`; run `scripts\build-release.ps1` and the test.
4. Regenerate the licences: `node scripts/generate-third-party-licences.mjs` in the repository root, then commit
   `Klacks.Distill.Ui/src/assets/licences/` (the helpers-ci step "third-party licences of the helper programs are up to date"
   fails otherwise).

## Signal helper (`distill-sm`, mautrix-signal and libsignal)

1. Choose the new mautrix-signal commit. Its `pkg/libsignalgo/libsignal` submodule names the libsignal commit; its tag is the
   libsignal version, and libsignal's `rust-toolchain` file names the Rust version.
2. `sm/scripts/pins.txt`: `mautrix_commit`, `libsignal_commit`, `libsignal_version`, `rust_version`, `source_date_epoch` (the
   commit time of the mautrix commit). New download hashes only when a toolchain (rustup, llvm-mingw, CMake, Ninja, libclang,
   nasm, protoc) changes; the sources of the digests are named at the top of `pins.txt`.
3. Both `go.mod` files: `sm/go.mod` and `sm/guard/testdata/bad/go.mod` (`go get go.mau.fi/mautrix-signal@<commit>`, then
   `go mod tidy` in `sm`).
4. The contract: the `libraryVersion` strings in the fixtures (`docs/helper-contract/`) are samples and stay as they are (a change
   would need `scripts\sync-contract.ps1` and a new pinned commit in `contract/manifest_test.go`). Only a change of the contract
   itself goes through `scripts\sync-contract.ps1`.
5. `sm/zbridge/pin_test.go`: the call sites it pins in the library source (file and line, for example
   `web/signalwebsocket.go:590`).
6. `sm/guard/provisioning_test.go` and `AllowedFields` in `sm/guard`: new fields of the library the helper writes.
7. The manual checks recorded in `docs/facts.md` (they are not automated): every writer to stdout in the linked code, the
   `fmt.Printf` in `github.com/beeper/argo-go/label`, the gRPC/TLS settings, and the websocket timeout that turns into
   `expired`. Record the new line numbers or the change in `facts.md`.
8. `sm/notices/rust-crates.json`: on a Linux machine with the pinned Rust toolchain,
   `cargo fetch --locked` in the libsignal checkout, then `node sm/scripts/rust-notices.mjs <libsignal> sm/notices/rust-crates.json`.
   A crate without a licence file stops the script: `--fetch-upstream` takes its text from the upstream repository at the
   published commit; check every new file by eye, then `--verify-upstream`. The CI step "Rust crate notices drift" compares the
   committed file with a fresh one; on red its artifact `rust-crates` is the right file.
9. A newer `github.com/ncruces/go-sqlite3-wasm` changes `GO_UPSTREAM` in `scripts/generate-third-party-licences.mjs` (version and
   SHA-256 of the wasm2go licence text).
10. Regenerate the licences as for WhatsApp; this also writes `sm/THIRD-PARTY-NOTICES.txt`.
11. Run `sm-build` without `release_tag` until it is green (reproducibility, drift, guard, smoke).

## Go patch release

All `toolchain` lines (`go.mod`, `sm/go.mod`, `sm/guard/testdata/bad/go.mod`), `GO_VERSION` in `.github/workflows/sm-build.yml`,
every `go-version` in `helpers-ci.yml`, the Go path on the WSL build machine, the Go version named in `README.md` ("Release build"). Then the licences (the Go standard library entry
names the version).

## Shipping the new Signal helper

1. Start `sm-build` with a new `release_tag` (`distill-sm-vYYYY.MM.N`, N counts within the month). It creates a release draft
   only when every target was built twice with identical results.
2. Write the new tag, the `sha256` of `distill-sm-linux-amd64` (from `SHA256SUMS`), the `notices-sha256` of
   `THIRD-PARTY-NOTICES.txt` and `built` (the date of the draft, `YYYY-MM-DD`) into `deploy/distill-sm.pin`.
3. The owner decides when the draft is published; a draft is enough for the server release. Never delete a release that a pin
   names.
4. Deploy (`deploy/deploy.ps1`). Users of their own PCs download the new binary and change the hash in their configuration
   (README, "Installing").
