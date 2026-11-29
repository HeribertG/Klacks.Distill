# Facts checked while building (spike results)

One row per `[check]` of the plan. Date, source, result.

## Task 7: whatsmeow log interface

- Date: 2026-11-29. Source: `go doc go.mau.fi/whatsmeow/util/log Logger` at `go.mau.fi/whatsmeow v0.0.0-20261127144454-3fe87b230cba` (pin `3fe87b2`).
- Result: package `waLog` (`go.mau.fi/whatsmeow/util/log`), interface `Logger` with exactly `Warnf(msg string, args ...any)`,
  `Errorf(msg string, args ...any)`, `Infof(msg string, args ...any)`, `Debugf(msg string, args ...any)`, `Sub(module string) Logger`.
  The plan's `...interface{}` and the library's `...any` are the same type.

## Task 2: contract extraction

- Date: 2026-11-29. `git archive` applies the system-wide `core.autocrlf=true` of Git for Windows (LF blobs without an `eol`
  attribute came out as CRLF, so `git hash-object` refused the copy). `scripts/sync-contract.ps1` therefore runs
  `git -c core.autocrlf=false -c core.eol=lf archive` and `git hash-object --no-filters`.
- `tar` is bsdtar 3.8.9 (Windows). The contract path set has 30 files at `535f19b`.
