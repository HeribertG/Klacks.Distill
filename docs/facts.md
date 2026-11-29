# Facts checked while building (spike results)

One row per `[check]` of the plan. Date, source, result.

## Task 7: whatsmeow log interface

- Date: 2026-11-29. Source: `go doc go.mau.fi/whatsmeow/util/log Logger` at `go.mau.fi/whatsmeow v0.0.0-20261127144454-3fe87b230cba` (pin `3fe87b2`).
- Result: package `waLog` (`go.mau.fi/whatsmeow/util/log`), interface `Logger` with exactly `Warnf(msg string, args ...any)`,
  `Errorf(msg string, args ...any)`, `Infof(msg string, args ...any)`, `Debugf(msg string, args ...any)`, `Sub(module string) Logger`.
  The plan's `...interface{}` and the library's `...any` are the same type.

## Task 14: spike H2, encrypted SQLite (ncruces/go-sqlite3 v0.38.1, adiantum VFS)

- Date: 2026-11-29, Windows 11 ARM64, Go 1.27.4, `CGO_ENABLED=0`. `go list -m -versions github.com/ncruces/go-sqlite3`: v0.38.1 is the
  newest version, so there is no newer release whose notes could change the plan's choice.
- `go doc github.com/ncruces/go-sqlite3/driver Open`: `func Open(dataSourceName string, fn ...func(*sqlite3.Conn) error) (*sql.DB, error)`;
  "accepts zero, one, or two callbacks; the first is called when the driver opens a new connection, the second before it closes one".
- `go doc github.com/ncruces/go-sqlite3/vfs/adiantum`: the package exists in v0.38.1 (the "not in the latest version of its module" note on
  pkg.go.dev was about an older version); importing it registers the VFS `adiantum`; keys by URI `key`/`hexkey`/`textkey` or, to keep
  them out of the URI, `PRAGMA key=`/`hexkey=`/`textkey=` "immediately after opening a connection". Exported: `Wrap`, `HBSHCreator`.
- (a) `file:<escaped path>?vfs=adiantum` selects the VFS: with `?vfs=adiantum` removed the main file and the journal hold the plaintext
  canary and the `SQLite format 3` magic (tests fail); with it, neither does.
- (b) `PRAGMA hexkey='...'` in the init callback, first, is accepted before the first read. Replacing the key by zeros in that line makes
  `TestTheWrongKeyIsUnreadable` fail, so the pragma really sets the key. A wrong key is `session.ErrStoreUnreadable`; the right key opens again.
- (c) A Windows path works as `file:C:/Users/.../store.db?vfs=adiantum`; no `file:///C:/` form is needed. `url.URL.EscapedPath` is needed: with
  the raw path a folder named `with space #1 %41 &x` is not found (the store lands elsewhere); with it the file is created there.
- (d) `sqlstore.NewWithDB(db, "sqlite3", nil)` accepts a nil logger (`NewWithWrappedDB`: `if log == nil { log = waLog.Noop }`).
- (e) `TestWhatsmeowStoreUpgradesOnIt` (whatsmeow `Upgrade` + `GetFirstDevice` on the encrypted store, one open connection): 0.02-0.04 s
  on Windows ARM64. No deadlock with `SetMaxOpenConns(1)`.
- Does adiantum encrypt the journal? Yes. `TestTheJournalOfAnOpenTransactionIsEncrypted` reads `store.db-journal` while a transaction that
  overwrites the canary is open: the file exists, is not empty and holds no plaintext. Red proof: with `?vfs=adiantum` removed the same test
  fails with "the journal holds the old page in clear" (not with "must have a journal"), so the scan can see the plaintext.
- `journal_mode` after whatsmeow's `Upgrade` is still `delete` (`TestJournalModeStaysDeleteAfterTheLibraryUpgrade`); the library does not
  switch the store to WAL.
- Mutations of `Open` (restored afterwards): `journal_mode=WAL` fails the journal test ("must have a journal") and the journal-mode test
  (`"wal"`), while the whatsmeow upgrade itself still succeeds on WAL; `foreign_keys=OFF` fails the upgrade test with whatsmeow's
  "foreign keys are not enabled" (F8), which shows the init-callback pragmas take effect on every connection the store opens.
- No `github.com/mattn/go-sqlite3` and no `modernc.org/sqlite` in `go list -deps -test ./...` (P2).
- Modules the build now needs beyond the plan's list, all pulled in by the named modules (`go.sum` pins them): `ncruces/go-sqlite3-wasm/v6`
  v6.7.35401 and `ncruces/julianday` (by go-sqlite3), `golang.org/x/crypto` v0.59.0 and `lukechampine.com/adiantum` v1.1.1 (by the adiantum VFS),
  `github.com/google/uuid`, `go.mau.fi/util`, `go.mau.fi/libsignal`, `filippo.io/edwards25519`, `google.golang.org/protobuf`,
  `github.com/petermattis/goid`, `golang.org/x/exp` (by whatsmeow's `store/sqlstore`). `go get` of the sqlstore package raised
  `golang.org/x/tools` from v0.52.0 to `v0.52.1-0.20261106145633-d407941a339a` (`go mod graph`: required by `golang.org/x/exp@v0.0.0-20261113113407-e3970619a1a4`,
  which the sqlstore package pulls in; the module's own go.mod now names it too); `go mod download golang.org/x/tools golang.org/x/mod`
  was needed afterwards so that `go tool staticcheck` finds its go.sum entries. Licences of the new modules were not checked.
- `go mod tidy -diff` is not empty: go.mod is unchanged, go.sum would gain 8 lines (hashes of test-only dependencies of dependencies, among
  them `github.com/mattn/go-sqlite3`, which is not built or linked) and lose the 2 stale `golang.org/x/tools v0.52.0` lines. Not applied,
  because tidy downloads those unplanned modules; `go build`, `go vet`, `go test`, `go mod verify` pass without it.
- Linux/amd64 (the CI target), checked on this ARM64 Windows PC: `GOOS=linux GOARCH=amd64` `go build ./...`, `go vet ./...`, `go test -c` of every package
  and the prebuilt staticcheck all exit 0. The Linux-only tests were compiled, not run.

## Task 11: Distill's handling of `state linking`

- Date: 2026-11-29. Source: `git show 535f19b:Klacks.Distill.Api/Infrastructure/LinkedDevices/HelperLineParser.cs` (line 68, the pinned
  contract commit) of the Distill worktree (read only). The parser maps the wire state `linking` to `HelperNetworkState.Linking`, and the contract fixture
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

## Task 15: guard D15 (revision I1)

- Date: 2026-11-29. `go get golang.org/x/tools/go/packages golang.org/x/mod/modfile` without versions: MVS resolved
  `golang.org/x/tools v0.53.0` (was `v0.52.1-0.2026…` from Task 14; downloaded) and kept `golang.org/x/mod v0.43.0`. `go tool staticcheck ./...`
  still runs. `go get go.mau.fi/whatsmeow@<pin>` was needed as well, because the guard loads packages that import the library's root
  package: it added whatsmeow's own requirements (`github.com/coder/websocket v1.8.15`, `github.com/beeper/argo-go v1.1.2`,
  `elliotchance/orderedmap/v3`, `vektah/gqlparser/v2`, `golang.org/x/net v0.63.0`) and 12 `go.sum` lines.
- The bad sample is its own module `guard/testdata/bad` (also holding `good/`, the positive sample of every allowed use). Its `go.mod` was
  made by `go get go.mau.fi/whatsmeow@<pin>` inside it (no `go mod tidy`); `GOPROXY=off go list ./...` and `go build ./...` work there.
- The guard loads the packages for `windows/arm64` and `linux/amd64` (`packages.Config.Env`), because `*_linux.go` files are invisible on a Windows
  host. A temporary `core/preview/zz_linux.go` with `os.WriteFile` was found only through the linux pass.
- `TestDataPackagesCannotReachTheNetwork` failed at once: the closure of the data packages reaches `net` through four third-party packages,
  not through a library package: `golang.org/x/sys/windows` (`types_windows.go`), `github.com/rs/zerolog` and `zerolog/internal/json`
  (net.IP field encoders), `github.com/google/uuid` (`node_net.go`: `net.Interfaces` for a hardware address). None reaches `net/http`,
  `crypto/tls`, the websocket package or the client package. `NetworkPackages` is unchanged. The plan's remedy (move one data package out of
  `DataPackages`) cannot help, because the importers are leaves of the closure. Instead `TypeOnlyNetImporters` excuses exactly the import of `net`
  by exactly these four packages; an unlisted importer fails, and a stale entry fails too (shrink-only). Deviation V5, reported to the coordinator.
