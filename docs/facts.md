# Facts checked while building (spike results)

One row per `[check]` of the plan. Date, source, result.

## Task 7: whatsmeow log interface

- Date: 2026-11-29. Source: `go doc go.mau.fi/whatsmeow/util/log Logger` at `go.mau.fi/whatsmeow v0.0.0-20261127144454-3fe87b230cba` (pin `3fe87b2`).
- Result: package `waLog` (`go.mau.fi/whatsmeow/util/log`), interface `Logger` with exactly `Warnf(msg string, args ...any)`,
  `Errorf(msg string, args ...any)`, `Infof(msg string, args ...any)`, `Debugf(msg string, args ...any)`, `Sub(module string) Logger`.
  The plan's `...interface{}` and the library's `...any` are the same type.

## Task 11: Distill's handling of `state linking`

- Date: 2026-11-29. Source: `git show origin/main:Klacks.Distill.Api/Infrastructure/LinkedDevices/HelperLineParser.cs` of the Distill
  worktree (read only). The parser maps the wire state `linking` to `HelperNetworkState.Linking`, and the contract fixture
  `link-qr-refresh` carries it. Not traced further into the link flow: whether any consumer rejects a `state linking` before the first
  code `linkStep` was not verified. The plan names `LinkingLineHandler` for this check, but that class only gates `message` and `revoked`
  until the supervisor adopted the helper; it does not look at `state` lines.

## Task 12: lifetime

- Date: 2026-11-29. `setpgid`, `umask` and `getppid` are Linux-only (`lifetime_linux.go`); the Linux tests (`lifetime_linux_test.go`)
  type-check here (`GOOS=linux go vet`, `go test -c`, staticcheck built for the host and run with `GOOS=linux`) but were not run.
  `go tool staticcheck` with `GOOS=linux` set fails (it builds the tool itself for linux and cannot run it); build the tool once
  (`go build -o <dir>\staticcheck.exe honnef.co/go/tools/cmd/staticcheck`) and run that with `GOOS=linux` instead.

## Task 13: x/sys/windows functions [check N10]

- Date: 2026-11-29. Source: `go doc golang.org/x/sys/windows` at `v0.50.0`. All of these exist with the shapes the plan uses:
  `GetNamedSecurityInfo(objectName string, objectType SE_OBJECT_TYPE, securityInformation SECURITY_INFORMATION) (*SECURITY_DESCRIPTOR, error)`,
  `SE_FILE_OBJECT`, `DACL_SECURITY_INFORMATION`, `PROTECTED_DACL_SECURITY_INFORMATION`, `GetCurrentProcessToken() Token`,
  `Token.GetTokenUser() (*Tokenuser, error)`, `(*SECURITY_DESCRIPTOR).String() string` (SDDL), `SecurityDescriptorFromString`,
  `(*SECURITY_DESCRIPTOR).DACL()`, `SetNamedSecurityInfo(...)`.
- A file created in a folder with the Distill DACL carries only inherited ACEs (`ID` flag); the check therefore skips the protected and
  inherited tests for the file (`allowInherited`). Verified by running the Windows test with the file check switched to the folder rule:
  the second assertion of `TestADistillStyleFolderPasses` failed.
- The SDDL reader splits ACEs by parenthesis depth (a conditional ACE contains nested parentheses) and treats every ACE type except
  `D`, `OD`, `XD` as an allow ACE, so object and conditional allow ACEs for other accounts are caught too.

## Task 2: contract extraction

- Date: 2026-11-29. `git archive` applies the system-wide `core.autocrlf=true` of Git for Windows (LF blobs without an `eol`
  attribute came out as CRLF, so `git hash-object` refused the copy). `scripts/sync-contract.ps1` therefore runs
  `git -c core.autocrlf=false -c core.eol=lf archive` and `git hash-object --no-filters`.
- `tar` is bsdtar 3.8.9 (Windows). The contract path set has 30 files at `535f19b`.
