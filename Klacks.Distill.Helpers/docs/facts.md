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

## Task 16: whatsmeow source facts H4, H4b, H6, H7, H8b, H9 (read, not run)

Date 2026-11-29. Source: `C:\Users\hgasp\go\pkg\mod\go.mau.fi\whatsmeow@v0.0.0-20261127144454-3fe87b230cba\` (pin `3fe87b2`), read only;
`go doc` for signatures. Paths below are relative to that folder. Nothing was run against the network.

**Stop check (design: no presence, typing, read receipt, history request by the library itself): passed.** Every producer of those
nodes is a public function that only the application calls: `SendPresence` (`presence.go:64`, tag `presence` at `:83`),
`SendChatPresence` (`presence.go:130`, tag `chatstate` at `:137`), `SubscribePresence` (`presence.go:97`), `MarkRead` (`receipt.go:202`),
`BuildHistorySyncRequest` (`send.go:588`, a builder; no caller inside the library). `grep` over all non-test sources finds no internal call of
any of them. The things the library does send by itself are listed under H9.

- **H7a names.** Contact store: `Client.Store.Contacts` is `store.ContactStore` (`go doc go.mau.fi/whatsmeow/store ContactStore`);
  read with `GetContact(ctx, user types.JID) (types.ContactInfo, error)`. `types.ContactInfo` = `Found bool`, `FirstName`, `FullName`,
  `PushName`, `BusinessName`, `RedactedPhone string`. The message carries `MessageInfo.PushName` (sender's push name) and
  `MessageInfo.VerifiedName *types.VerifiedName` (business name through `Details.GetVerifiedName()`); the library writes both into the
  store itself in the background (`message.go:56-60`, `updatePushName`, `updateBusinessName`).
- **H7b group label.** The library keeps no group name locally: `groupCache` (`group.go:657`) holds only members, admins and mode. Names arrive
  by `events.GroupInfo.Name` (a change) or by `Client.GetGroupInfo(ctx, jid) (*types.GroupInfo, error)` (`group.go:626` -> `getGroupInfo`
  `:667`): one IQ `get` in namespace `w:g2` with `<query request="interactive"/>` per call, never answered from the cache. It also writes
  LID mappings and redacted phones into the store. Decision for Task 19: cache the name in memory for 24 h per group, at most one
  `GetGroupInfo` per group per day. `types.GroupInfo` embeds `GroupName` (field `Name`).
- **H7c LID map.** `Client.Store.LIDs` is `store.LIDStore`: `GetLIDForPN(ctx, pn types.JID) (types.JID, error)`,
  `GetPNForLID(ctx, lid types.JID) (types.JID, error)` (and writers, which stay off the list). The message gives `MessageInfo.SenderAlt` and
  `RecipientAlt`; `handleEncryptedMessage` stores the pair itself (`message.go:51-55`).
- **H7d own account.** `store.Device`: `ID *types.JID` (phone-number JID, nil before pairing), `LID types.JID`, `PushName string`,
  `BusinessName string`, `Platform string`; methods `GetJID()`, `GetLID()`. OS info: `store.SetOSInfo(name string, version [3]uint32)`
  (`store/clientpayload.go:159`) sets `store.DeviceProps.Os` and the version. `store.DeviceProps` is a package variable
  (`*waCompanionReg.DeviceProps`, `:124`) with `PlatformType` (default `UNKNOWN`; pairing code and QR read it, `pair.go:97`),
  `RequireFullSync=false` and a `HistorySyncConfig`. Version: `whatsmeow.GetLatestVersion(ctx, httpClient *http.Client) (*store.WAVersionContainer, error)`
  (`update.go:32`, one HTTPS GET of `socket.Origin`; `nil` client = `http.DefaultClient`, which honours the proxy environment) and
  `store.SetWAVersion(store.WAVersionContainer)`; the container is `[3]uint32`.
- **H7e MessageInfo.** `events.Message{Info types.MessageInfo, Message *waE2E.Message, IsEphemeral, IsViewOnce, IsViewOnceV2,
  IsViewOnceV2Extension, IsDocumentWithCaption, IsLottieSticker, IsAudioSticker, IsGroupMentioned, IsBotInvoke, IsEdit, IsSpoiler,
  SourceWebMsg, UnavailableRequestID, RetryCount, NewsletterMeta, RawMessage}`. `MessageInfo` embeds `MessageSource{Chat, Sender types.JID;
  IsFromMe, IsGroup bool; AddressingMode; SenderAlt, RecipientAlt types.JID; BroadcastListOwner; BroadcastRecipients}` and has `ID`,
  `ServerID`, `Type`, `PushName`, `Timestamp time.Time`, `Category`, `Multicast`, `MediaType`, `Edit`, `VerifiedName`, `DeviceSentMeta`.
  `types` constants: `DefaultUserServer="s.whatsapp.net"`, `GroupServer="g.us"`, `LegacyUserServer="c.us"`, `BroadcastServer="broadcast"`,
  `HiddenUserServer="lid"`, `NewsletterServer="newsletter"`, `BotServer="bot"`, `HostedServer="hosted"`, `HostedLIDServer="hosted.lid"`,
  `MessengerServer`, `InteropServer`; `StatusBroadcastJID = NewJID("status", BroadcastServer)` (`types/jid.go:42`). Methods `JID.ToNonAD()`
  (`:100`), `IsEmpty()` (`:249`), `IsBot()` (`:129`), `IsBroadcastList()` (`:123`). The mapper's server names in Task 17 match these strings; the
  `hosted` servers are not handled by it. Other events used later: `OfflineSyncCompleted{Count}`, `LoggedOut{OnConnect, Reason}`,
  `TemporaryBan{Code, Expire time.Duration}`, `KeepAliveTimeout{ErrorCount, LastSuccess}`, `UndecryptableMessage{Info, IsUnavailable, UnavailableType, DecryptFailMode}`.
- **H7f handler type.** `type EventHandlerWithSuccessStatus func(evt any) bool` (`client.go:846` registers it). `dispatchEvent`
  (`client.go:1033`) stops at the first handler that returns **false** and reports `handlerFailed`; the message paths then `return` without
  the ack and without the delivery receipt (`message.go:312-315` unavailable, `:426-429` undecryptable, `:465-468` messages). So a
  handler that returns false makes the network redeliver (N1/N2). With `SynchronousAck` the ack and the receipt run inline after the handlers
  (`receipt.go:112` `backgroundIfAsyncAck`, `message.go:501`).
- **H4 handler concurrency.** Not serial. The per-connection `handlerQueueLoop` (`client.go:940`) runs one node handler at a time, but it
  waits on the handler in 30 s steps (10 times) and then continues "in the background", so a handler blocked in `Deliver` for more than
  5 minutes lets the next node run in parallel (`client.go:984-997`). Besides, many events are dispatched with `go cli.dispatchEvent(...)`
  (`client.go:564,633`; `connectionevents.go:43,51,64,68,78,128,135,141`; `keepalive.go` timeouts) and `Connected` comes from the connect
  goroutine (`connectionevents.go:204`). The engine's serialisation (one message in flight) is therefore needed, not decoration.
  Consequence of the queue: while one message waits for `ack`, whatsmeow processes no further node of that connection.
- **H4b store deadlock.** Settled by reading: the handler is never called inside a store transaction. The only transaction around
  decryption is `DoDecryptionTxn` (`message.go:563`), used only when `EnableDecryptedEventBuffer` is true (`message.go:529`), which the
  guard pins to false; it ends before `dispatchEvent`. No other `DoTxn` outside `store/sqlstore`. `SetMaxOpenConnections(1)` stays;
  `core/sqlitestore` is unchanged. A contact or LID read in the handler can only wait for another short store use (for example the
  background `updatePushName`), not for itself.
- **H6 traffic.** A successful keep-alive produces no event: `keepAliveLoop` (`keepalive.go:31-62`) emits `KeepAliveTimeout` on failure and
  `KeepAliveRestored` after a failure, nothing on success; the keep-alive IQ is also excluded from the receive log (`isKeepAliveNode`,
  `keepalive.go:91`, `client.go:912`). What the helper can observe: every event it is handed, plus (optional) every non-keep-alive received
  node through the `Recv` sub-logger (`client.go:913`, `recvLog = log.Sub("Recv")` at `:285`). Decision: `lastServerTrafficUtc` = time of the
  last event of any type except `Disconnected` (m3), plus `Connected`. In Distill's supervisor the traffic watchdog (`HelperSupervisor.WatchSignalAsync`,
  `SignalTrafficStaleMinutes = 10`) runs for `HelperNetwork.Signal` only (`HelperSupervisor.cs:292,551` at `535f19b`), so a quiet WhatsApp connection is not
  restarted for stale traffic.
- **H8b connect context.** `Connect()` = `ConnectContext(cli.BackgroundEventCtx)` (`client.go:530`). `unlockedConnect(ctx)` (`:578`) passes the context to
  `fs.Connect(ctx)` (`:605`), `keepAliveLoop(ctx, fs.Context())` (`:614`) and `handlerQueueLoop(ctx, fs.Context(), ...)` (`:615`); the frame socket
  keeps `parentCtx = ctx` (`socket/framesocket.go:100`) and `readPump(conn, ctx)` (`:116`). The 515 reconnect after pairing is skipped only when
  `DisableLoginAutoReconnect` is set (`connectionevents.go:27`; the field, `client.go:94`, is never assigned); `EnableAutoReconnect` does not decide it.
  The plan therefore uses `Connect()` only and `ConnectContext` is not on the allow-list.
- **H9 what the library sends by itself** (each item checked against the source; the README text of the revision needs two corrections, marked):
  1. A **delivery receipt** per decrypted message: `sendMessageReceipt` (`receipt.go:285`), called at `message.go:501` after the handlers; with
     `sendActiveReceipts == 0` (nothing calls `SendPresence`) its type is `inactive` (`receipt.go:292-293`), which the official apps do not show
     (doc comment `receipt.go:245-256`). Besides the receipt, a `<ack class="message">` stanza (`receipt.go:156`).
  2. A **retry receipt** to the sender when decryption fails: `sendRetryReceipt` (`message.go:436,440`, defined `retry.go:475`).
  3. **Peer messages to the own phone only**: `SendPeerMessage` builds `SendRequestExtra{Peer: true}` to `getOwnID().ToNonAD()` (`send.go:491-497`), node
     `<message category="peer">` (`send.go:1062`). Users: app-state key requests (`appstate.go:526-545`) and `immediateRequestMessageFromPhone`
     (`retry.go:454-458`), which returns at once while `AutomaticMessageRerequestFromPhone` is false (`retry.go:455`).
  4. The **history-sync receipt** (type `hist_sync`): `message.go:913-915`, sent unless `ManualHistorySyncDownload && DisableManualHistorySyncReceipt`
     (the guard does not allow the second field, so it is sent). With `ManualHistorySyncDownload = true` the blob is never downloaded (`message.go:907`).
     A receipt `peer_msg` answers incoming peer-category protocol messages (`message.go:941-945`).
  5. After every connect: **pre-key count query and upload** when the count is low (`connectionevents.go:187-196`), then one `<iq xmlns="passive"><active/></iq>`
     (`SetPassive(false)`, `connectionevents.go:200,216-229`), then the `Connected` event, then the unified-session report when `UnifiedSessionInterval > 0`
     (`:206-208`, node `ib`/`unified_session`, `client.go:1147-1171`, at most once per interval). **Correction to the README text: the `active` IQ is sent once per connect, not periodically**;
     the periodic part is the keep-alive IQ (`w:p`, 20-30 s, `keepalive.go:20-25`), which is not a message.
  6. **App-state fetches** (IQ namespace `w:sync:app:state`, `appstate.go:487`...): after a server-sync notification (`notification.go:79`), after an app-state key share
     (`message.go:870`), plus `MarkNotDirty` (`appstate.go:653`, namespace `urn:xmpp:whatsapp:dirty`). **Correction: the library does not send app-state patches by itself**
     (`SendAppState` is public and unused internally); the README should say "requests for app-data updates".
  7. Pairing sends its own nodes (`pair.go`), and `Logout` an IQ; both only in the link and unlink flows.
- **H9 tripwire facts.** `sendNodeAndGetData` (`client.go:1006`) marshals the node (`:1017`), logs it with `cli.sendLog.Debugf("%s", &node)` for every node that is not the
  keep-alive (`:1022-1024`) and only then writes the frame (`:1025`). The log call is synchronous and **before** the send, so an exit inside the logger would prevent
  that send. `sendLog = log.Sub("Send")` (`client.go:68,286`), so the `waLog.Logger` the helper passes to `NewClient` is asked for `Sub("Send")`. The node text is
  `binary.Node.String()` (`binary/xml.go:38`): `<tag attr="value" .../>` or `<tag ...>children</tag>`; **attributes are sorted alphabetically** (`:50-64`), values
  are formatted `%v`; `IndentXML` defaults to false; media tokens are redacted. A forbidden node is recognisable from the opening tag: `presence`, `chatstate`,
  `receipt` with `type="read"`, `"read-self"` or `"played"`, and `message` without `category="peer"`. Not built here (Task 19).
- **`util/log` is not a data package.** It cannot reach the network, but `waLog.Stdout(module, minLevel, color)` (`util/log/log.go:81`) writes every log line, including
  whatever the library formats into it, with `fmt.Printf` to stdout (`:65`), which is the contract channel. It was in the plan's `DataPackages`, so a call to it would have passed the guard. Removed
  from `DataPackages`; a call is now "not allow-listed" (`bad.go` pins it). The helper's own bridge (`core/logsink`, since 2026-12-07 `wa/walog`) only implements the `Logger` interface and calls nothing of the package.
  Task 20's leak scan should still assert that nothing but contract lines reaches stdout.
- **Allow-list entries added** (all resolved by the guard on real calls in `guard/testdata/bad/good`): `GetLatestVersion`, `store.SetWAVersion`, `store.SetOSInfo` (start);
  `store.ContactStore.GetContact`, `store.LIDStore.GetLIDForPN`, `store.LIDStore.GetPNForLID`, `store.Device.GetJID`, `store.Device.GetLID`, `Client.GetGroupInfo` (read).
  Writers of the same stores stay off (`TestRefusedFunctionsAreNotAllowListed`). A field of `store.DeviceProps` (`Os`, `PlatformType`,
  `RequireFullSync`, `HistorySyncConfig.*`) does need an exact `AllowedFields` entry (`go.mau.fi/whatsmeow/store.DeviceProps.<Field>` = the one value text), although `waCompanionReg` is a
  data package: the guard follows a selector chain down to its qualified package variable (`TestAFieldOfALibraryPackageVariableNeedsItsExactEntry`). No entry was added: which
  `PlatformType`/`Os` Task 19 needs (device name from `start`, QR versus code link) is its decision, and the entry goes in with it. Copying the variable into a local one first stays invisible (named limit).
  Not added although the plan's step names them: nothing else; `Container.NewDevice` is not needed because `GetFirstDevice` creates a device when none exists
  (`store/sqlstore/container.go:165-175`).

## Task 18: extraction getters [check H7e]

- Date: 2026-11-29. `go doc` at the pin. All getters of the plan exist: `waE2E.ProtocolMessage.GetKey() *waCommon.MessageKey` (so the type in the plan's test is
  `waCommon.MessageKey`, package `go.mau.fi/whatsmeow/proto/waCommon`), `MessageContextInfo.GetLimitSharing()` and `GetLimitSharingV2()` (both `*waCommon.LimitSharing`,
  `GetSharingLimited() bool`), `Message.GetPollCreationMessageV3()`, `ContextInfo.GetExpiration() uint32`, `GetMentionedJID() []string`, `GetParticipant() string`,
  `AudioMessage.GetPTT()`, `GetViewOnce()` on image, video and audio, `JID.ToNonAD()`, `JID.IsEmpty()`.
- The library also has `PollCreationMessageV4` (a `FutureProofMessage`), `V5`, `V6`, and `ContactsArrayMessage`; the extraction handles them (kind `poll`, kind `other`).
  `ContextInfo` is also carried by location, live location, contact, contacts array and poll messages: a mention or reply of the own account carried by any of them counts.
- `events.Message.UnwrapRaw` (`types/events/events.go:385-445`) unwraps device-sent, bot-invoke, ephemeral, view-once (v1, v2, v2 extension), spoiler, group-mentioned,
  audio sticker, lottie sticker, document-with-caption and edited wrappers in this order and copies the raw `MessageContextInfo` onto the unwrapped message when it has
  none (`:441-443`), so `LimitSharing` is read from `e.Message`. A group-wide mention arrives as `GroupMentionedMessage` (`IsGroupMentioned`, `:421-424`); its
  `ContextInfo.GroupMentions` lists groups. Not verifiable without a phone: whether such a message also lists the owner in `MentionedJID` (the extraction then would count it as a personal mention).
- Not handled by the plan's mapper, so not delivered as a note: messages in `broadcast` lists other than status (their chat is the list) are treated as a direct chat keyed by the list id;
  `hosted` and `hosted.lid` servers are direct chats by default. To be looked at in the supervised run.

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

## Task 19: adapter facts (whatsmeow `3fe87b2`, source read in the module cache, nothing run against the network)

- Date: 2026-11-29.
- **Device name (binding item 6).** `store.DeviceProps.Os` is the companion's OS string in the registration payload (`store/clientpayload.go:174`
  marshals `DeviceProps`); its default is `whatsmeow`. `PlatformType` (default `UNKNOWN`) only selects the client type of the QR
  (`getQRClientType`, `pair.go:94-117`) and the passkey device type. Decision: the helper sets `DeviceProps.Os` and nothing else, as
  `store.DeviceProps.Os = &name` in `setDeviceName` (guard entry `go.mau.fi/whatsmeow/store.DeviceProps.Os` = `&name`, pinned by
  `TestTheDeviceNameEntryAcceptsOnlyItsExactValue`; `PlatformType`, `Version`, `HistorySyncConfig` stay refused). Not `store.SetOSInfo`: it also
  rewrites `DeviceProps.Version` and the user agent's `OsVersion`/`OsBuildNumber` (`"0.1"` becomes `"0.1.0"`), a change of fingerprint without any use.
  The unit test pins that platform type and version stay at the library defaults. **Whether the phone then lists `Klacks Distill (read-only)`
  on the QR path is not verified (it needs a phone); R2 measures it.** The default `HistorySyncConfig` still announces history support; the helper
  never downloads history (`ManualHistorySyncDownload`), and shrinking the announcement was not part of the decision.
- **`Connect()` when connected.** `unlockedConnect` returns `ErrAlreadyConnected` (`client.go:586`) when a connected socket exists; the adapter treats that
  as connected (no `state unreachable`). It never calls `ConnectContext`.
- **`Disconnect()`** sets `expectedDisconnect` (`client.go:714-716`), which makes `WaitForConnection` return false (`client.go:517`), and waits up to
  5 s for the handler queue to end (`unlockedDisconnect`, `client.go:741-749`). `Logout` sends the IQ, calls `Disconnect()` and `Store.Delete`; it emits no event.
- **515 after pairing** (`connectionevents.go:26-35`): `go func(){ cli.Disconnect(); cli.connect(ctx) }()`. The `Disconnect()` sets `expectedDisconnect`,
  so a `WaitForConnection` started at `PairSuccess` returns false. The business-account path therefore waits for the first `Connected` that follows
  (handler flag `businessWaiting`), then unlinks in its own goroutine with its own 10 s, because `closeSocketWaitChan` runs only after the `Connected`
  handler returned. A 30 s timer covers a reconnect that never comes (the unlink then connects by itself). Not unit-tested through a library
  client (a fake client interface would hide the calls from the guard); the flag logic is tested with an injected unlink; R2 measures the real thing.
  **Closed in the fix round (`docs/fix-round-tasks-19-20.md`):** when the unlink does not get through within its 10 s (or the adapter is closed first), the device is deleted from the local store before `linkFailed businessAccount` is reported, so the store never keeps a business device id. The device then stays listed on the phone until the owner removes it there; the helper cannot do more without a logged-in connection.
- **Panics in the handler.** `dispatchEvent` (`client.go:1033-1048`) recovers a panic, logs it and returns `handlerFailed = false`; the message path then
  acknowledges the message. `Adapter.handle` therefore recovers itself, writes `protocolError` and returns true (P9: a deterministic panic with `false` would redeliver forever).
- **Undecryptable stanzas with `SynchronousAck`** (plan [check 7]): when the handler returns false, the unavailable and undecryptable paths return before the
  ack and the delivery receipt (`message.go:312-315`, `:426-429`), the same as the message path (`:465-468`). With true they are acknowledged. The adapter returns the `Deliver` result for the view-once note and true for everything it drops.
- **Tripwire (binding item 7), H9 follow-up.** Every writer of a frame after the handshake: `sendNodeAndGetData` (`client.go:1025`, logs the node on `sendLog` first),
  `retryFrame` (`request.go:212`, re-sends an IQ that went through `sendNodeAndGetData` before) and the handshake frames (`handshake.go:45,124`, before login). So a
  presence, chat state, receipt or message node cannot reach the socket without the `Send` log call first; an exit inside it prevents the write. The node text
  is `Node.String()` with a value receiver, so `fmt.Sprint(&node)` works, attributes sorted, quotes `"`, leading `<tag`; `TestForbiddenOutgoing` builds real `binary.Node` values.
  Not provable here: that no library path writes through some other function in a later version (the pin is exact; the grep must be repeated on every bump).
- **What else can write to stdout (binding item 5), found by reading the non-test sources of `go list -deps ./cmd/distill-wa`** (grep for `os.Stdout`,
  `fmt.Print*`, `println(`, `log.Print/Fatal/Panic`; generators, examples and tests ignored):
  1. `go.mau.fi/libsignal@v0.2.3/logger` (pure-Go protocol library under whatsmeow; nothing calls `logger.Setup`): its default logger prints Info, Warning and Error
     lines with `fmt.Println` to **stdout** (`DefaultLogger.go:21`; Debug is discarded); the library has 58 call sites at all levels, many of them `logger.Error("Error deserializing ...: ", err)`. **This was a real
     hole: a corrupt incoming message would have put a non-JSON line with the library's error text on the contract channel.** Closed by `logsink.SilenceLibsignal` (since 2026-12-07 `walog.SilenceLibsignal`)
     (called first in `runWith`); `TestTheSignalProtocolLibraryWritesNothingToStdout` fails with the original default (seen: `[ERROR] ... Error deserializing session: ...` on stdout), and
     `TestTheStandardLoggersAreSilenced` checks it through `runWith`. `go.mau.fi/libsignal` is now a direct requirement in `go.mod` (the `// indirect` comment was dropped by hand; `go mod tidy` was not run).
  2. `go.mau.fi/whatsmeow/util/log.Stdout` (`log.go:65`, `fmt.Printf`): never called; the guard refuses it (`bad.go`).
  3. `github.com/beeper/argo-go/label` `Encode` (`label.go:299`, `fmt.Printf` on an unexpected label kind): in the link closure (whatsmeow's GraphQL encoding); the helper calls nothing that encodes GraphQL.
     **Not covered by a test; a bump must repeat this grep.**
  4. zerolog's `ConsoleWriter` and `mattn/go-colorable` write to `os.Stdout` only when somebody builds a console logger; nobody in the closure does. `ncruces/go-sqlite3/embed` (prints on import) is not in the closure.
  5. A Go runtime panic or `fatal error` writes a stack trace to **stderr**, not a code; that cannot be silenced from inside the process.
  The leak test therefore proves the helper's own writes and the two process-wide loggers plus libsignal's; it cannot prove a library that calls `fmt.Println` directly in a path nobody exercised.
- **After `Store.Delete` the client is unusable.** `Logout` (and the device-removed stream error) call `Device.Delete`, which sets `Deleted` and replaces all stores by a `NoopStore`
  (`store/store.go:296-297`); `unlockedConnect` then returns `ErrDeviceDeleted` (`client.go:579`). Consequence: after the business-account removal (or any successful unlink) a second
  `link` in the same helper process would fail as `networkRefused`. Every path that deletes the device now ends the helper: `unlink` (answers `unlinked`, `bye`), a logged-out event (`state loggedOut`, `bye`) and, since the fix round, `linkFailed businessAccount` (followed by `bye`, exit 0).
- **Group label reads.** `GetGroupInfo` is called with a 10 s timeout, at most once per group and 24 h; a failed read is cached for 10 min (otherwise every message of a group would ask WhatsApp again).

## Fix round after Tasks 19 and 20

- Date: 2026-11-29. whatsmeow `3fe87b2` read in the module cache, nothing run against the network. Every item has a test that failed first.
- **Business account: the device never stays stored, the helper ends.** `removeBusinessAccount` (`wa/adapter/handler.go`): `unlink` (10 s); when it
  does not confirm, `Client.Disconnect()` and a local `store.Device.Delete`, and only then `linkFailed businessAccount`. `Close` does the same local
  delete when a business account still waits for its reconnect (shutdown or end of stdin inside the 30 s window). The state stays "removing", so no
  message of that account is acknowledged afterwards. `store.Device.Delete` is allow-listed with its own purpose `forget`, confined to `forgetDevice`
  (`guard.ForgetOnlyIn`; the bad sample calls it outside, the good sample inside). It writes only the local store, as `Logout` does after its request.
  Deviation: `TestRefusedFunctionsAreNotAllowListed` listed `Device.Delete` as "never"; it now pins "only purpose forget". The phone keeps listing
  the device until the owner removes it there; the helper cannot do more without a logged-in connection.
- **The session ends the helper on `linkFailed businessAccount`:** `linkFailed`, `bye`, exit 0 (`onLinkFailed`). The client is dead after the device
  delete, so a later `link` in the same process could only fail. **This exit is not in contract sections 3 and 4; Distill's maintainer must accept
  `bye` and exit after `linkFailed businessAccount` and start the helper again for the next attempt (like check item 14).**
  Not covered: a crash or kill between `PairSuccess` (the library saves the device) and the removal leaves the business device in the store.
- **Cancel cannot be lost.** The engine creates the link context itself (`context.WithCancel`) before it starts the adapter's `Link`, and `cancelLink`
  cancels it synchronously; `Adapter.CancelLink` is gone. While a link is pending, `link` is answered `badCommand` (also before the adapter reported
  `state linking`).
- **Every end of a link is mapped.** `linkFailureReason`: cancelled and expired come from the context, `outdated` and `expired` from the last QR channel
  item, everything else is `networkRefused`, including a QR channel that closes without a last item (it does when the context is done, `qrchan.go:125-131`;
  the loop used to return without a report). A `Disconnected` during the link is remembered (`linkDropped`) and turns the channel's "timeout" into
  `networkRefused` instead of `expired`.
- **Events outside a link.** `events.PermanentDisconnect` (last case of the switch) is `state unreachable`; that covers `ConnectFailure` (the library
  emits it only for reasons it does not handle itself) and `CATRefreshError`. During a link and on a device that is not linked (`own().PN` empty) a
  `Disconnected` or permanent disconnect writes no state line.
- **Queue.** `pushTerminal` keeps a queued unlink (`opUnlink`), the unlink command uses `pushUnlink`; a close or shutdown queued later runs behind it.
  In the real binary the 3 s `CloseWait` and `os.Exit` can still end the process before a queued unlink got its turn behind a very slow `Connect`: the
  queue no longer drops it, the process end can.

## Security review round after Task 20 (2026-11-30)

- Action pins re-read with `gh api repos/actions/checkout/git/ref/tags/v7.0.1` and `repos/actions/setup-go/git/ref/tags/v7.1.0`: both are lightweight tags (`object.type` = `commit`) and resolve to `3d3c42e5aac5ba805825da76410c181273ba90b1` and `d8cbb8045d7f43706b9177cceb36c1f91a6644d5`, the pins in `ci.yml`.
- `govulncheck` is not in CI: it reads its vulnerability database from `vuln.go.dev`, not from the Go module proxy, and `golang.org/x/vuln` is not a module of `go.mod`. A run needs a decision of the owner (one more download source, one more tool dependency).
- Group info query, checked in the module cache at `3fe87b2`: `Client.GetGroupInfo` sends an `iq` (`sendGroupIQ`, namespace `w:g2`, type `get`, child `query request=interactive`) to the group JID and writes the LID mappings of the members into the local store. `Client.lastUnifiedSessionSend` is a plain struct field (zero at start), so the daily unified session report is sent at the first `Connected` of every process (`connectionevents.go`, `sendUnifiedSession(true)`).
- Linux: `lifetime.Prepare` also sets `RLIMIT_CORE` 0/0 and `PR_SET_DUMPABLE` 0. Contract section 1 names only `setpgid`, `getppid`, signals to the process group and the kill; nothing reads `/proc/<pid>` of a helper. Red proof: the cross-compiled test binary (`GOOS=linux GOARCH=arm64`) run in WSL Ubuntu (aarch64) failed with `RLIMIT_CORE is 0/18446744073709551615` before the change and passed after it.

## Signal (mautrix-signal febc9a6, read 2026-12-05)

Date 2026-12-05. Source: `go.mau.fi/mautrix-signal@v0.2611.1-0.20261127142423-febc9a661a62` (pin `febc9a6`) in the module cache
(`C:\Users\hgasp\go\pkg\mod\...`, identical module version in WSL `~/dsm/gomod`), `go.mau.fi/util@v0.11.2-0.20261123232031-42f343a1bef8`,
`github.com/coder/websocket@v1.8.15`. Read only; nothing was run against the network. Paths are relative to `pkg/signalmeow/` unless
prefixed. Plan: `docs/superpowers/plans/2026-12-05-klacks-distill-sm-helper.md` (super repository). Every file:line below was opened in this
reading unless it says "from the research copy, not re-read". The completeness of the lists in F5 (ack exceptions) and F7 (automatic sends)
rests on the cited reads plus the greps named there; it is not a proof that no other path exists.

### F1-F15

- **F1 store.** `store.NewStore(db *dbutil.Database, log dbutil.DatabaseLogger) *Container` (`store/container.go:32`); `Upgrade(ctx)` (`:48`);
  `GetAllDevices` (`:136`); `DeviceByACI(ctx, uuid.UUID) (*Device, error)` returns `nil, nil` on `sql.ErrNoRows` (`:155-161`);
  `DeleteDevice(ctx, *DeviceData)` (`:242`). `dbutil.NewWithDB(*sql.DB, rawDialect string)` (`util dbutil/database.go:184`).
  Every account table has `FOREIGN KEY (account_id) REFERENCES signalmeow_device (aci_uuid) ON DELETE CASCADE` (`store/upgrades/00-latest.sql:32,43,53`, …),
  so the cascade needs `foreign_keys=ON` on SQLite. Migrations run multi-statement `Exec` (two `ALTER TABLE` in one `db.Exec`, `store/upgrades/20-fix-backup-chat-columns.go:28-31`).
  **Corrected:** the plan says "no mattn import in signalmeow/libsignalgo". `libsignalgo/storeutil.go:28` imports `github.com/mattn/go-pointer`
  (a cgo pointer registry, not a database driver). True claim: no `mattn/go-sqlite3` import in `signalmeow` or `libsignalgo`.
- **F2 event buffer.** Interface `GetBufferedEvent`, `PutBufferedEvent`, `ClearBufferedEventPlaintext`, `DeleteBufferedEventsOlderThan`
  (`store/event_buffer.go:26-37`). Every use dereferences `cli.Store.EventBuffer` at call time: `receiving_decrypt.go:124,151`,
  `receiving.go:136,439` (no other reference). `scanDevice` sets it back to the SQL store (`store/container.go:129`). Put runs inside
  `DoDecryptionTxn` (`receiving_decrypt.go:145-160`). A row with nil plaintext returns `EventAlreadyProcessed` (`:128-136`), which
  `handleDecryptedResult` acks (`receiving.go:483-491`). Clear runs in the defer only when `handlerSuccess` (`receiving.go:434-452`).
  **Signatures and not-found convention (read 2026-12-05, Task 4):** `GetBufferedEvent(ctx, ciphertextHash [32]byte) (*BufferedEvent, error)`,
  `PutBufferedEvent(ctx, ciphertextHash [32]byte, plaintext []byte, serverTimestamp uint64) error`,
  `ClearBufferedEventPlaintext(ctx, ciphertextHash [32]byte) error`, `DeleteBufferedEventsOlderThan(ctx, maxTS time.Time) error`; no transaction
  parameter (`store/event_buffer.go:32-37`). `BufferedEvent{Plaintext []byte, ServerTimestamp uint64, InsertTimestamp int64 (ms)}` (`:26-30`).
  **Not found is `nil, nil`**: the SQL store maps `sql.ErrNoRows` to `nil, nil` (`:58-59`), and `bufferedDecryptTxn` treats `err != nil`
  as failure (`receiving_decrypt.go:124-127`), `buf != nil` as buffered (`:128`) and `buf == nil` as "decrypt now" (`:145`). A known entry with
  nil `Plaintext` is processed (`:131-136`). The SQL `Put` is a plain `INSERT` without conflict handling, so a second put of the same hash fails
  there; the library never does it (Put follows a miss of Get). `DeleteBufferedEventsOlderThan` deletes `insert_timestamp < maxTS AND plaintext IS NULL`
  (`:52`): only processed rows. **Table:** `signalmeow_event_buffer(account_id, ciphertext_hash, plaintext, server_timestamp, insert_timestamp)`
  (`store/upgrades/21-event-buffer.sql`, `00-latest.sql:67`), with `FOREIGN KEY (account_id) REFERENCES signalmeow_device`; it needs a device row,
  so a test that wants a row in it first calls `Container.PutDevice`. In the helper `sm/membuffer` keeps the same semantics in memory; the wrapper
  `sm/adapter.eventBuffer` returns `nil, nil` for a miss. Guard: building a `store.BufferedEvent` literal needs three `AllowedFields` entries
  (`event.Plaintext`, `event.ServerTimestamp`, `event.Inserted.UnixMilli()`).
- **F3 provisioning.** `PerformProvisioning(ctx, store.DeviceStore, deviceName string, allowBackup bool) chan ProvisioningResponse` (`provisioning.go:88`);
  URL first (`:116`), then `StateProvisioningError` or `StateProvisioningDataReceived` (`:126-132`). `allowBackup=false` drops `backup5`
  (`:319-322`). Linking writes the device row (`:244`) and reloads it (`:249`). **Refined:** the 2-minute timeout (`:95`) covers only the
  provisioning socket and the wait for the phone; `finishProvisioning`, which includes `confirmDevice` (`PUT /v1/devices/link`), runs on
  the outer ctx (`:126`).
- **F4 client.** `NewClient(device *store.Device, log zerolog.Logger, evtHandler func(events.SignalEvent) bool) *Client` (`client.go:88`);
  `EventHandler` (`:65`); `SyncContactsOnConnect bool` (`:53`, zero value false); `StartReceiveLoops(ctx) (chan SignalConnectionStatus, error)`
  (`receiving.go:108`, channel buffered 128); `StopReceiveLoops() error` (`receiving.go:301`) closes both sockets and gRPC, cancels the loops,
  waits for them and sets `AuthedWS`, `UnauthedWS`, `GRPC` to nil (`:302-306`), so a later `StartReceiveLoops` on the same client passes the
  "already connected" checks (`client.go:121-123,137-139`). Idle primary: `func (s *SignalWebsocket) PrimaryDeviceIdle() bool`
  (`web/signalwebsocket.go:115`); guard name `go.mau.fi/mautrix-signal/pkg/signalmeow/web.SignalWebsocket.PrimaryDeviceIdle` (pointer receiver,
  reached as `cli.AuthedWS.PrimaryDeviceIdle()`).
- **F5 ack.** One request goroutine per socket handles requests strictly in order (`web/signalwebsocket.go:226-266`): handler error → no
  response at all (`:250-251`); response → queued (`:252-258`), written by `writeLoop` (`:607-620`). `incomingAPIMessageHandler` returns the
  200 only after `handleDecryptedResult` returned (`receiving.go:394-405`); the handler runs inside it, before. Handler false →
  `ErrHandlerFailed` (`:434-437`), plaintext kept (`:449-451`). Acked whatever the handler says: no sender address (`:456-463`), non-ACI sender
  (`:470-476`), already processed (`:483-491`), decryption error not urgent, implicit hint or "old counter" (`:502-509`), sync transcripts
  (return values of `incomingDataMessage`/`incomingEditMessage` discarded, `:801,803`), sync from a non-self sender (`:633-636`), typing
  (`:662-672`), DecryptionErrorMessage content (`:557-565`), NullMessage/StoryMessage/unknown (`:690-696`), blocked DM (`:1083-1085`),
  `QueueEmpty` (`:343-345`), `PrimaryDeviceSeen` (`:554`), `IdentityChange` (`client.go:103-105`), `ProfileKeyChanged` (`profile.go:162`). A `DecryptionError` answered false is
  never acked (`receiving.go:505-509,519-521`).
- **F6 connection.** Events `receiving.go:44-52`. `LoggedOut` on 403, or 401 with basic auth; the connect loop returns
  (`web/signalwebsocket.go:312-315`). 5xx/429 → `Disconnected` + retry (`:309-311`); any other non-101, 499 included → `Error` + retry
  (`:316-318`). Backoff 10 s, +5 s, max 60 s (`:217-219,284-291`). `events.LoggedOut` also from a PNI pre-key 422 (`keys.go:636-643`).
  **Corrected:** "FatalError (>500 errors)" counts only drops of an established connection: `errorCount++` is at `:441`, while every
  handshake failure (`:305-330`) `continue`s before it. A permanent 499 therefore retries forever and never becomes `FatalError`.
  **Corrected:** the 499 → `DeprecatedVersionError` mapping (`groups.go:1485`) exists only in group **writes** (`patchGroup` `:1543`,
  `createGroupOnServer` `:1767`); the group read answers 499 with a plain `unexpected response status: 499` (`groups.go:671-672`).
  The status channel forwards a status only when its event type differs from the last one sent (`receiving.go:252`).
- **F7 automatic sends.** Capabilities PUT on connect (`receiving.go:273`, `provisioning.go:384-391`); pre-key check at once, then every
  36-60 h, 5-30 min after an error (`keys.go:604-657`); contact sync request only if `SyncContactsOnConnect` (`receiving.go:283-285`);
  storage-key request if `MasterKey == nil` (`:286-288`); storage sync on sync `Keys` (`:750`) or `FetchLatest STORAGE_MANIFEST` (`:756`);
  delivery receipt after handled data/edit messages when the handler succeeded (`:698-703`, `sendDeliveryReceipts` `:1117-1127` →
  `SendMessage`), skipped for probable message requests (`sending.go:786`) and blocked DMs; retry receipt on every **retriable** decryption
  error (`receiving.go:511-517`, `retry.go:44`); reply to an incoming retry receipt (`receiving.go:557-565`, `retry.go:103-240`); PNI
  identity fetch (`receiving.go:965`); contacts blob download (`:806-845`); pings every 30 s (`web/signalwebsocket.go:42-44,389-418`).
  Profile and group fetches are never automatic: `RetrieveGroupByID` is called only by `UpdateGroup` (`groups.go:1575,1599`) and
  `SendGroupMessage` (`sending.go:594`); `RetrieveProfileByID` only by `fetchContactThenTryAndUpdateWithProfile` (`contact.go:82`), whose callers
  are `ContactByACI`, `ContactByACIWithRefreshAfter`, `ContactByE164` (`contact.go:100,104,117`). The send path (`sendContent`, `sending.go:894`)
  reads profile keys locally (`ProfileKeyForSignalID`, `:913,939`) and uses the group id only for sealed-sender content (`:202-204,271`).
- **F8 routes.** (1) WS requests: `SendRequest` (`web/signalwebsocket.go:628`) → `sendRequestInternal` (`:659`, sets `RequestTime` `:671`) →
  `writeLoop` logs `"Sending WS request"` at Debug (Warn if older than 10 s) with `request_verb`, `request_path` **before** `wspb.Write`
  (`:576-600`). `pushOutgoing` has exactly two callers: requests (`:668`) and responses (`:254`), so every request carries a `RequestTime`
  and is logged. A request older than 1 min is not written and not logged: `writeLoop` returns an error (`:581-583`), which ends that connection. (2) HTTP: `web.SendHTTPRequest` (`web/web.go:109-166`) and
  `web.GetAttachment` (`:226-275`) over `web.SignalHTTPClient`/`SignalUploadHTTPClient` (`:71-80`); every WS handshake goes through
  `web.OpenWebsocket` → `SignalHTTPClient` (`web/signalwebsocket.go:701-713`; coder `dial.go:88` copies the client per dial, so a
  `Transport` set before the dial is used). (3) Raw writes: provisioning (`provisioning.go:335,361,480`), CDSI (`contactdiscovery.go:116-140`).
  (4) gRPC `grpc.chat.signal.org:443` (`web/grpc.go:117`), own TLS credentials, not `SignalHTTPClient`; the client is created at connect
  (`receiving.go:87`). Whether it dials before its first RPC was not determined here.
- **F9 keepalive.** See E4 below; `log.Trace().Msg("Sent keepalive")` at `web/signalwebsocket.go:416`.
- **F10 log hazards.** `"Raw event data"` with `raw_data` at Trace (`receiving.go:532-536`); `sender_e164` added to the decrypt logger
  (`receiving_decrypt.go:380-388`); provisioning message with private keys at Trace (`provisioning.go:192`); unknown WS request logged whole at
  Warn (`receiving.go:347`). Response-body and dbutil query-arg hazards: from the research copy (`web/signalwebsocket.go:524-530`,
  `web/web.go:189-214`, `util dbutil/log.go:128-135`), not re-read.
- **F11 unlink.** `Unlink(ctx)` = `DELETE /v1/devices/<id>` on the authed WS (`provisioning.go:393-399`); `ClearKeysAndDisconnect`
  (`receiving.go:321-331`); `Container.DeleteDevice` (`store/container.go:242`).
- **F12 names.** `RecipientStore.LoadAndUpdateRecipient(ctx, aci, pni, updater)` (interface `store/recipient_store.go:40`, impl `:214`): a nil
  updater becomes a no-op (`:218-222`); **refined:** when no row exists it **does** insert one (`:264-268`, write when
  `changed || len(entries) == 0`, `:297`). `ContactByACI` (`contact.go:99`) refreshes the profile over the network. `RetrieveGroupByID(ctx, gid, 0)`
  (`groups.go:739-754`): in-memory `GroupCache`, else `fetchGroupByID` (`:634`) → group credentials over the WS (`groups.go:334-335`) +
  `GET https://storage.signal.org/v2/groups` (`:660`).
- **F13 events.** `events/message.go:27-125` (`MessageInfo` `:47-55`, `ChatEvent` `:57-60`, `DecryptionError` `:62-66`, `LoggedOut` `:117`);
  `ChatEventContent` = `*DataMessage | *TypingMessage | *EditMessage` (`protobuf/signalpb/extra.go:5-11`). `ChatID` = `groupOrUserID`
  (`receiving.go:709`). Protobuf field line numbers (`SignalService.pb.go`): from the research copy, not re-read.
- **F14 logging.** `signalmeow.SetLogger(zerolog.Logger)` (`misc.go:33-41`), once per process, fixed level Info, events carry
  `component=libsignal` (`misc.go:47-68`). `dbutil.NoopLogger` (`util dbutil/log.go:24`). Where Rust logs go without `SetLogger`: not determined.
- **F15 cgo.** `pkg/libsignalgo/libsignal-ffi.h` is in the module; `libsignalgo/cflags.go` holds only `#cgo LDFLAGS: -lsignal_ffi -ldl -lm -lz -lstdc++`.
  That type checking needs no `libsignal_ffi.a` follows from LDFLAGS being link-only; **not run in this task**.

### E5: sender of every decrypted envelope (Task 0 Step 2)

- **Found, not `[none]`.** Two lines on the receive-context logger carry the sender ACI before any send for that envelope is started, and neither
  depends on the handler:
  - `"Decrypted message"` (Debug, `receiving.go:548`), context field **`sender_name`** (set at `:537-541` as `Stringer(theirServiceID)`; despite
    the name it is the service id, for an ACI the bare UUID text, `libsignalgo/serviceid.go:107-111`). Logged for every envelope that passed
    the ACI check (`:470-476`) and has non-nil content, before the primary-device check, the retry-receipt branch (`:557-565`), the content
    switch and the delivery receipt (`:698-703`).
  - `"Decryption error with known sender"` (Error, `receiving.go:493-499`), field **`sender`**. Logged before the `DecryptionError` event
    (`:502-509`) and before the retry receipt goroutine (`:511-517`).
- **Retry-receipt gap: closable.** An incoming retry receipt arrives as `PLAINTEXT_CONTENT` (`receiving_decrypt.go:94-108`) or as sealed-sender
  plaintext (`:412-423`, `SenderAddress` set at `:369`). Both carry content, so `"Decrypted message"` with `sender_name` is logged first; the reply
  goes to that same sender (`retry.go:117,235`) in a goroutine started afterwards (`receiving.go:564`). `retry.go:225-234` also logs
  `"Responding to decryption error message"` (Debug, `sender_service_id`) right before the send.
- **A second gap the plan did not name:** our own retry receipt goes out for every **retriable** error (`receiving.go:511`), while the
  `DecryptionError` event fires only for urgent ones (`:502-504`). Its destination never appears in an event; it does appear in
  `"Decryption error with known sender"`.
- Consequence for E5: the recent-destination set must be fed from these two log lines (fields `sender_name` and `sender`), not from handler
  events. Then every legitimate `PUT /v1/messages/<dest>` of F7 has a preceding line with `<dest>` (own ACI for the sync requests). Sends go
  over **both** sockets: sealed sender uses the unauthed WS (`sending.go:981-983`), so the tripwire reads `"Sending WS request"` lines of both
  `websocket_type` values. The path is `/v1/messages/<ServiceID.String()>` with no query (`sending.go:975`); a PNI destination is `PNI:<uuid>`.

### E6: HTTP allow-list (Task 0 Step 3)

Hosts from `web/web.go:45-51`: `chat.signal.org`, `storage.signal.org`, `cdn.signal.org`, `cdn2.signal.org`, `cdn3.signal.org`. A WS handshake
reaches the `RoundTripper` as `GET https://<host><path>` (coder `dial.go:194-204`).

| Call site (reachable without a refused function) | Host | Method | Path |
|---|---|---|---|
| Provisioning socket, `PerformProvisioning` (`provisioning.go:97-101`) | `chat.signal.org` | GET | `/v1/websocket/provisioning/` exact |
| Link confirm socket, `confirmDevice` (`provisioning.go:423-427`) | `chat.signal.org` | GET | `/v1/websocket/` exact |
| Authed and unauthed chat sockets (`web/signalwebsocket.go:274-279,304`) | `chat.signal.org` | GET | `/v1/websocket/` exact (authed carries basic auth in the URL) |
| Storage manifest (`storageservice.go:303-309`, reached by sync messages) | `storage.signal.org` | GET | `/v1/storage/manifest` and `/v1/storage/manifest/version/<n>` |
| Storage records (`storageservice.go:415`), a read despite the verb | `storage.signal.org` | PUT | `/v1/storage/read` exact |
| Group read, `RetrieveGroupByID` → `fetchGroupWithMasterKey` (`groups.go:660`) | `storage.signal.org` | GET | `/v2/groups` **exact** |
| Contacts blob, sync `Contacts` (`receiving.go:810` → `attachments.go:87` → `web.GetAttachment`) | `cdn.signal.org`, `cdn2.signal.org`, `cdn3.signal.org` (by `cdnNumber`, `web/web.go:232-251`) | GET | `/attachments/<id or key>` (`attachments.go:49-57`) |

- **Changes Task 6's `Rule`:** a prefix match on `/v2/groups` would also pass `GET /v2/groups/logs/…` (`GetGroupHistoryPage`, `groups.go:1820-1821`)
  and `GET /v2/groups/avatar/form` (`UploadGroupAvatar`, `attachments.go:419-421`). The group read and the three socket paths need an exact match.
- The CDN rule cannot tell the contacts blob from a message attachment (same `GetAttachment`); message attachments are reached only through the
  refused `DownloadAttachment*` and `FetchAndProcessTransfer` (`backup.go:243`).
- **`SignalUploadHTTPClient` has no allowed call site:** it is used only when `HTTPReqOpt.Upload` is set (`web/web.go:153-156`); grep finds
  `Upload: true` only in `attachments.go:347,372` (`UploadAttachment`, refused).
  Its filter refuses everything.
- Refused (not on the list): CDSI socket `cdsi.signal.org` (`contactdiscovery.go:45,110-116`, only from `LookupPhone`), all other
  `SendHTTPRequest` callers (`attachments.go:326,341,367,421,453`, `groups.go:719,1521,1751,1821`, `profile.go:352`, `sticker.go:70,152`).
- WS (not HTTP) paths the allowed functions use, for Task 6's WS rules: `GET /v1/storage/auth` (`serviceauth.go:44,61`); `GET
  /v1/certificate/auth/group?…` (`groups.go:334-335`, group read); `GET /v1/profile/<aci>…` on the unauthed socket (`profile.go:266,284`,
  `ContactByACI`); `GET /v1/certificate/delivery…` (`sending.go:83`); `GET /v2/keys/<serviceid>/<device>?pq=true` (`keys.go:435`); `GET`/`PUT
  /v2/keys?identity=aci|pni` (`keys.go:547-548,372,560`). The plan's `GET /v1/config` does not exist; the library has `GET /v2/config` only in
  `GetRemoteConfig` (`client.go:157`), with no internal caller.
- `StorageSync` logs through `cli.Log`, not the receive context (`storageservice.go:63-64`).

### E10: outdated (HTTP 499) on the chat socket (Task 0 Step 4)

- Type: `web.HTTPStatusError{StatusCode int; Status string}` (`web/web.go:169-176`, **value** receiver `Error()`), built at
  `web/signalwebsocket.go:308` and wrapped with `%w` (`:318`), passed unchanged into `SignalConnectionStatus.Err` (`receiving.go:237-241`).
  Test: `var se web.HTTPStatusError; errors.As(status.Err, &se) && se.StatusCode == 499`. A `*web.HTTPStatusError` target does not match.
- `resp` is non-nil on a non-101 answer (coder `dial.go:165-167`), so the status reaches `:306-318`.
- Limits: the status does not say which socket (authed or unauthed) failed; both connect to the same URL and both map 499 the same way.
  The channel drops a status whose event equals the last one sent (`receiving.go:252`): a 499 after an earlier `Error` (e.g. a dial error once the backoff reached its maximum,
  `web/signalwebsocket.go:325-333`) is not forwarded. With no `FatalError` for handshake failures (F6), the adapter's own 499 check is the only stop.

### E4: keepalive (Task 0 Step 5)

- Confirmed. Line `web/signalwebsocket.go:416`: `log.Trace().Msg("Sent keepalive")`, level **trace**. `log` is
  `zerolog.Ctx(ctx).With().Str("loop", "signal_websocket_connect_loop")` (`:196-198`) of the ctx given to `Connect` (`:142`), which
  `connectAuthedWS`/`connectUnauthedWS` built from the ctx of `StartReceiveLoops` (`receiving.go:109,113` → `:89-99` → `client.go:125-131,141-146`).
  `cli.Log` is not involved.
- Distinguishing field: **`websocket_type`**, value `"authed"` (`client.go:127`, plus `username` = `<aci>.<device>`) or `"unauthed"` (`client.go:143`).
  The CDSI socket uses `"contact"` (`contactdiscovery.go:104`) but has no ping loop of its own on this path.
- Logged only when `pingTimeoutCount == 0`; the first good ping after a failure logs `"Recovered from ping error"` at Debug instead (`:412-414`).

### Step 5b: redelivery in stay mode

- Read in this worktree; `Klacks.Distill.Api/Infrastructure/LinkedDevices/` is identical to the local tracking ref `origin/main` `e19511d1`
  (`git diff --quiet`; not fetched in this task).
- **Distill does not reconnect after a nack or an ack timeout.** `HelperSession.HandleMessageAsync` only writes `ack` or `nack`
  (`HelperSession.cs:427-428`). The ack timeout lives in the helper (`core/session/delivery.go:101-108`, warn code `ackTimeout`); Distill only
  logs the stderr code (`HelperStderrSink.cs:26-31`). The supervisor sends `disconnect` + `connect` only when server traffic is stale
  (`HelperSupervisor.cs:827-841`, `HelperWatchdog.TrafficStale`, 10 min, `LinkedDeviceDefaults.SignalTrafficStaleMinutes`), which the
  keepalive of E4 prevents.
- Consequence (plan, Step 5b "if no"): the adapter schedules one `StopReceiveLoops` + `StartReceiveLoops` after a failed delivery, at most once per
  5 minutes (`RedeliveryReconnectMinutes = 5`); Task 9 tests it. `StopReceiveLoops` clears the sockets (F4), so the restart on the same client works.
  Each restart repeats the connect-time requests once both sockets are up (`receiving.go:265-288`): `PUT /v1/devices/capabilities`, an
  immediate pre-key check (`GET /v2/keys?identity=…`, uploads if low), and the storage-key request while `MasterKey == nil`.

### Step 5c: guard placement lists

- Current state: `UnlinkOnlyIn`, `ForgetOnlyIn`, `LinkOnlyIn` are single strings bound to `wa/adapter.Adapter` (`guard/allowlist.go:125,130,134,137`),
  compared with `!=` in `guard/guard_test.go:155-160`, swapped in `guard/guard_test.go:353-356` and pinned in `guard/refused_test.go:33,36`.
  Task 2 turns each into a set (`map[string]bool`) holding the WhatsApp and the Signal function and adapts those three places.

### Task 1: sm-build after the module layout change (run 47549541579, 2026-12-05)

- Change: `sm/` requires the helpers core (`replace ... => ../`); the probe builds from `./cmd/sm-probe` (binary name still `distill-sm`).
  `go mod tidy` drops the own-module `require` while no package imports it; it is kept by hand until Task 3 imports the core. The parent
  module's `go.mod` raises `golang.org/x/net` from v0.62.0 to v0.63.0 in `sm/`; the mautrix-signal and libsignal pins are unchanged.
- Result: green on all four targets, the two builds of every target are bit-identical (binary and `libsignal_ffi.a`), helpers-ci green on `d4776dea`.
- `libsignal_ffi.a` equals run 47494171674 on all four targets. The probe binary differs from that run on all four (the main package path is
  part of the build info), as expected.

| target | `ffi_sha256` (both runs) | `bin_sha256`, run 47549541579 (r1 = r2) | `bin_sha256`, run 47494171674 |
|---|---|---|---|
| windows-amd64 | `b2bb2dd50089116b09063035f521cdb018f9c642be8a7847b59a41d19c9c1eb3` | `cdb1962978ac9333b1da946eb80ff2011a0703f0366d9e4844c3961527f3504a` | `89215272f4db37f32e4030d1a66b0eb39cd855a86c3dc5932f01178cab7c2909` |
| windows-arm64 | `72b90a26de5c66df0adc7c131f4bc3c742131c0da8f2ddb17ba5ca520992d59b` | `84cf42297973d838f34d047ae96d5e79950fa095745bfb96b4975e09282e7366` | `6ed3aafb3a002d24aed1658082ff083befe980f3a40572ea5543b15f3e62272e` |
| linux-amd64 | `71812adb7c782d9a1130fc2682346de0876351663c47835ae7d36c9b08236b53` | `d7955d4f6503d67634c6ad548fcc1b281c97f3f5c449ce39291634f5bfb7542b` | `6eb82246250ac5e267d80bac63c22c503e3380ccabf01cc3d0741a641d9d67aa` |
| linux-arm64 | `b035140ef93ca0e50b8b4874ef85e59178cf30280aaaa933fdf7ea51aa9ed4ff` | `77cbbf25e5cfc6d4499e3e04ab3a7108c376b4c09e5504def8e0674767ed8bc2` | `11eb62248fe37de05d1004cc7e1b761ca020e32e96dadea13655f34a4e6292d2` |

### gRPC connection (read, not run; guard fix round 2, 2026-12-05)

Source read in the module cache: mautrix-signal `febc9a6`, google.golang.org/grpc v1.85.0. Nothing was run against the network.

- **Where it is made:** `StartReceiveLoops` → `startWebsocketsInternal` (`receiving.go:87`) calls `web.NewGRPCClient(cli.Store.BasicAuthCreds())`
  (`web/grpc.go:119-163`) before the two sockets. Two `grpc.NewClient` channels to `GRPCTarget = "dns:///grpc.chat.signal.org:443"`
  (`web/grpc.go:117`): `AuthConn` with `WithUserAgent(UserAgent)`, `WithTransportCredentials(credentials.NewTLS(SignalTLSConfig))` and
  `WithPerRPCCredentials` (basic auth `"<ACI>.<deviceID>"` and the device password, `store/device.go:69-73`); `UnauthConn` the same without the
  per-RPC credentials. Neither goes through `SignalHTTPClient`, so the HTTP filter of Task 6 (E6) does not cover it.
- **Lazy:** `grpc.NewClient` (`clientconn.go:183-258`) only parses the target, applies the options and enters idle
  (`initIdleStateLocked`); the resolver is built and DNS, TCP and TLS happen only in `exitIdleMode`. Its callers: the idleness
  manager's `ExitIdleMode`, reached from `OnCallBegin` when a stream or unary RPC starts (`stream.go:303`, `internal/idle/idle.go:193-232`),
  an explicit `ClientConn.Connect()` (`clientconn.go:736-737`), the deprecated `DialContext` (`clientconn.go:302`, not used here) and a
  testing hook (`clientconn.go:789-790`). The library calls no `Connect()`. `ResetConnectBackoff` (`receiving.go:298`, from `ForceReconnect`) loops over `cc.conns`,
  which is empty while idle, and only resets backoff (`clientconn.go:1179-1186,1662-1668`); `Close` (`receiving.go:309`) does not connect.
- **Who uses it:** in `pkg/signalmeow` only `ReportSpam` (`sending.go:1210-1218`, `Messages.ReportMessage`), `ResolveUsernameLink` and
  `ResolveUsername` (`username.go:45,82`, `AccountsAnonymous`), all three in `RefusedSignal`; `ForceReconnect` (also refused) has no caller
  inside signalmeow. The other callers are in `pkg/connector` (the Matrix bridge), which the helper does not import. So the channels stay
  idle and never dial as long as the guard holds: they are reachable only through refused functions, or through `cli.GRPC.AuthConn` /
  `cli.GRPC.*` from own code, which the guard now refuses (method of a non-library package on a library field, the generated clients as
  not allow-listed library methods).
- **Hooks the helper could use at runtime (none is used; each would need a reviewed `AllowedFields` entry or import):**
  - `web.SignalTLSConfig` (`web/web.go:67-70`) is an exported package variable; `credentials.NewTLS` clones it at `NewGRPCClient` time
    (`credentials/tls.go:222-238`, `CloneTLSConfig` keeps function fields), so a `VerifyConnection` set before `StartReceiveLoops` would run
    on the gRPC handshake and could refuse `ServerName == "grpc.chat.signal.org"` (the HTTP hosts differ). It runs after the TCP connect
    and the ClientHello (the SNI is already on the wire), before any request. The same config serves the HTTP transport (`web/web.go:73`).
  - `resolver.Register` (public, `resolver/resolver.go:47-54`, init time only, last one wins) could replace the `dns` scheme for every
    channel of the process.
  - The `HTTPS_PROXY` environment is honoured through the delegating resolver (`internal/resolver/delegatingresolver/delegatingresolver.go:41-42`).
  - `net.DefaultResolver` is what the grpc DNS resolver uses (`internal/resolver/dns/dns_resolver.go:92-94`); it is shared with all of `net`.
  - Not available: global dial options (`internal.AddGlobalDialOptions`, `dialoptions.go:45-48`) are in `grpc/internal`, not importable;
    the dialer is `internal.NetDialerWithTCPKeepalive()` (`internal/transport/http2_client.go:201`) unless a `WithContextDialer` is passed,
    which only the library's own call could do.
- **Decision (owner coordinator, Task 6, 2026-12-06): no runtime hook on `web.SignalTLSConfig`.** Setting `VerifyConnection` would be a write
  to a library package variable and need a new `AllowedFields` entry after the guard loop was closed, and the config is shared, not
  possibly shared: `signalTransport.TLSClientConfig = SignalTLSConfig` (`web/web.go:71-74`) serves chat, storage and CDN, so a wrong
  `VerifyConnection` would kill every connection of the helper. **Revisit trigger:** at every pin bump of mautrix-signal re-check that no
  automatic path (connect, receive loop, timers, allowed functions) uses `cli.GRPC`; switch to a hook only if such a path appears.

### Task 6: tripwire rules and HTTP allow-list (read in the module cache, `febc9a6`, 2026-12-06)

- **ID forms.** `ServiceID.String()` (`libsignalgo/serviceid.go:107-111`) writes an ACI as the bare lowercase UUID and a PNI as `PNI:<uuid>`
  (`ServiceIDType.String` `:44,46`, uppercase type). `sender_name` (`receiving.go:538`, `Stringer`) and `sender` (`:498`) use that form;
  both lines come after the non-ACI check (`:470-476`), so a fed sender is always an ACI. The send path is `/v1/messages/<recipient.String()>`
  (`sending.go:975`, `recipient libsignalgo.ServiceID`), so a PNI destination is `/v1/messages/PNI:<uuid>`. `sendContent` has a branch for
  the own PNI (`sending.go:928`); grep found no automatic caller that passes a PNI as destination (`NewPNIServiceID`/`PNIServiceID()` only at
  `provisioning.go:272`, `receiving.go:593,956`, `username.go:70`), and the tripwire stops such a send. The automatic PNI identity fetch
  (`receiving.go:956-965`) is `GET /v2/keys/PNI:<uuid>/1?pq=true`, allowed.
  `zbridge.normaliseServiceID` cuts the query, lowercases, drops `aci:`, keeps `pni:` and returns `""` for anything that is not a canonical
  UUID; `Recent.Add/Has` and the destination comparison use it, so a PNI never equals an ACI and an empty or malformed id never matches.
- **WS call sites (every `SendRequest`, grep 2026-12-06) and the tripwire verdict:** Allow: `PUT /v1/devices/capabilities` (`provisioning.go:386`);
  `GET /v2/keys?identity=aci|pni` (`keys.go:547-548,560`); `PUT /v2/keys?identity=…` (`keys.go:372`); `GET /v2/keys/<serviceid>/<device or *>?pq=true`
  (`keys.go:429-436`; the device segment is a number when a specific device is asked, the serviceid may be `PNI:<uuid>`); `GET
  /v1/certificate/delivery<query>` (`sending.go:83`); `GET /v1/certificate/auth/group?…` (`groups.go:334-335`); `GET /v1/profile/<aci>[/<version>[/<credential>?credentialType=…]]`
  on the unauthed socket (`profile.go:266-284`, `signalID uuid.UUID`, so always the bare ACI); `GET /v1/storage/auth` (`serviceauth.go:44,61`);
  `PUT /v1/messages/<dest>` (`sending.go:983,986`) to the own ACI or a recent sender; `DELETE /v1/devices/<id>` (`provisioning.go:394`) only
  while unlinking and only for the own device id (`cli.Store.DeviceID`). Repeated slashes are collapsed before matching; any PUT under
  `/v1/messages` without a valid destination (no dest, `/v1/messagesX`, a sub path) is Stop. Stop: `PUT /v1/messages/multi_recipient?…` (`senderkey.go:224,231`), `GET /v2/directory/auth` (`serviceauth.go:40`),
  `GET /v4/attachments/form/upload?…` (`attachments.go:280-281`), `GET /v1/sticker/pack/form/<n>` (`sticker.go:205`), `PUT /v1/accounts/name`
  (`devicename.go:65`, `UpdateDeviceName`, no caller in signalmeow), `PUT`/`DELETE /v1/accounts/<gcm|apn>` (`pushreg.go:46,48`, only from
  `RegisterFCM`/`RegisterAPNs`, no caller); `/v1/payments`, `/v1/challenge` (only a comment at `sending.go:1189`) and `PUT /v1/profile` have no
  call site and are listed as limits. Warn: `GET /v2/config` (`client.go:157`, `GetRemoteConfig`, no internal caller; there is no `/v1/config`).
  **Changed in the security fix round (2026-12-06):** under `/v1/devices` (root and subtree) only `PUT /v1/devices/capabilities` and the own
  unlink pass; everything else is Stop, so `GET /v1/devices/transfer_archive?timeout=…` (`backup.go:298-299`, the only other WS call site
  under that path) now stops the helper instead of warning. `/v1/archives` and `/v1/backup` (subtrees) are Stop as hard limits: no WS call
  site in signalmeow, the backup service is gRPC (`protobuf/rpc/backups`). `PUT /v1/devices/link` (`provisioning.go:472`) is a
  raw write (`web.CreateWSRequest`) on the provisioning-confirm socket, not `sendRequestInternal`, so it is never logged and never reaches the
  tripwire. No automatic read lives under `/v1/accounts/`.
- **HTTP host and port.** Every URL the library builds has no port: `SendHTTPRequest` and `GetAttachment` use `"https://" + host + path`
  (`web/web.go:117,252`), the sockets `url.URL{Scheme: "wss", Host: APIHostname, Path: WebsocketPath}` (`web/signalwebsocket.go:274-279`; the
  unauthed socket is the same URL with nil `User`, `client.go:146`; provisioning `provisioning.go:97-101,423-427`), and coder/websocket
  v1.8.15 only swaps `wss` to `https` before `http.NewRequestWithContext` (`dial.go:194-204`, also for redirects `:88-96`). The filter therefore
  requires scheme `https`, compares `URL.Hostname()` lowercased with port empty or `443`, matches the byte-exact `URL.EscapedPath()` (no
  cleaning; `/v2/groups/` and `/v1/websocket` are refused) and refuses dot segments. `r.Host` is not read. CDSI is `cdsi.signal.org`
  (`contactdiscovery.go:45,110-116`), refused. The storage manifest is two rules (exact `/v1/storage/manifest` and prefix
  `/v1/storage/manifest/version/`, `storageservice.go:303-305`), stricter than one prefix, so `/v1/storage/manifestX` is refused.
- **`OverrideURL`** (`web/web.go:103,118-119`) replaces the whole URL; it is set only in the upload path (`attachments.go:327,342,368`,
  `UploadAttachment`, refused; signed upload locations on foreign hosts), which goes through `SignalUploadHTTPClient` and its empty allow-list.
- **Preconditions for Tasks 9/10.**
  - The bridge logger for the receive context must run at Trace: `"Decrypted message"` (`receiving.go:548`) and `"Sending WS request"`
    (`web/signalwebsocket.go:597`) are Debug lines, and the keepalive is Trace (E4).
  - `Bridge.Write` -> `seen` -> `Recent.Add` must run synchronously on the library's goroutine (no async or diode writer between zerolog
    and the bridge); otherwise the delivery or retry receipt can be judged before its sender is recorded and is stopped.
  - `Context.Own` and `Context.OwnDevice` must be set before `StartReceiveLoops`: the storage-key request to the own ACI fires right after
    connect while `MasterKey == nil` (`receiving.go:286-288`).
  - `Stop` ends the process synchronously inside the `ws` callback (protocolError, then exit 5 `session.ExitTripwire`).
- **Honest limit.** The tripwire sees only verb and path, so it cannot tell a reply with content from a receipt to a recent sender. That
  the helper sends no content rests on the static guard (no send function is allow-listed); the tripwire promises only "no sends to
  strangers" (and no listed upload, directory, account or profile write request).

### Known gaps (Task 8)

- `DataMessage.AdminDelete` (a group admin removes a message) is ignored: no revoke is sent, the noted preview stays.
- `Payment` and `GiftBadge` in a direct message produce no note (no recognised content, so no Kind).
- A reply to the owner's story (`StoryContext`) is noted as a normal direct-message text.

### Task 9 notes (adapter, 2026-12-06)

- **A new client for every start (corrects Step 5b above).** `StopReceiveLoops` + `StartReceiveLoops` on the same client does not work as
  stated in Step 5b: the status combiner forwards only a status whose event differs from `cli.lastConnectionStatus` (`receiving.go:252`),
  and that field survives `StopReceiveLoops` (`receiving.go:301-315`), so a reused client never reports `connected` again. The adapter
  builds a fresh `signalmeow.NewClient` on the same device for every start (Connect, nack restart, restart after a fatal error or a failed
  start). Each restart loses the client's in-memory state: `GroupCache` and `ProfileCache` (`client.go:88-99`; group labels and profiles are
  fetched again within the adapter's own 24 h limits), the cached sender certificates (fetched again with `GET /v1/certificate/delivery`),
  and `storageKeyRequested`, so while `MasterKey == nil` the storage-key request to the own devices is sent again after every restart
  (`receiving.go:286-288`). The device, its stores and the memory event buffer are kept.
- **Restarts** go through one limiter (`redeliveryInterval`, 5 min; requests inside the interval are folded into one restart at the earliest
  allowed time): after a nack, after `FatalError` (the library stops retrying, `web/signalwebsocket.go:453-459`, and Distill reconnects only a
  connected helper) and after a failed `StartReceiveLoops`. No restart while Distill does not want a connection (disconnect, outdated, close)
  or while an unlink runs; a restart waits for the delivery in progress.
- **499:** besides the status channel, the HTTP filter's `OnStatus` hook sees every handshake answer (`OpenWebsocket` goes through
  `web.SignalHTTPClient`), so a 499 after another error is caught too. On `/v1/websocket/` the account is `outdated` and the loops stop; on
  `/v1/websocket/provisioning/` the link fails with `outdated`.
- **`expired`** depends on coder/websocket v1.8.15 replacing a timed-out read error with `ctx.Err()` (`read.go:255-257`), which wspb and
  provisioning wrap with `%w`. Re-check at every pin bump.
- **Empty `phoneLast2`** (a device without a usable number) would be rejected by Distill (`HelperLineParser.cs:420`, pattern `^[0-9]{2}$`).
  Deferred: Signal provisioning carries the number.
- **Cancel in the last seconds of a link:** the adapter drains the provisioning responses for up to 10 s and reports a device that was
  stored as `linked`. If the library itself fails after the server confirmed the device, the phone may keep an inactive entry under
  "Linked devices".
- **zerolog global level:** Open refuses a level above Trace (the bridge would be blind); it surfaces as `internal` plus `storeError`. It is a
  build defect, not a runtime condition; `cmd/distill-sm` checks it before it reads stdin: it writes one `protocolError` line and exits
  with code 6 (`exitBuildDefect`; the session's codes are 0 clean, 3 protocol fault, 4 output broken, 5 tripwire).
- **Not emitted:** `alreadyLinked` (in the schema, not in `core/contract`): the engine refuses `link` while linked.
- **Primary idle (final review, 2026-12-06).** The adapter reads `cli.AuthedWS.PrimaryDeviceIdle()` once, at each "connected" of the current
  generation (`sm/adapter/connection.go` `watch`, under `conn`), and reports `primaryIdle` after `connected`; a `PrimaryDeviceSeen` event
  resets it to `connected` (`sm/adapter/handler.go`). It does not poll per heartbeat, because the library sets the flag only from the
  `X-Signal-Alert: idle-primary-device` header of the authed handshake (`web/signalwebsocket.go:342`) and clears it only when a message
  from the primary device (device 1, younger than 24 h) arrives (`receiving.go:549-553`, which also fires `PrimaryDeviceSeen`). Between
  those two points the value cannot change, and `session.Adapter` has no heartbeat hook to poll from.
- **`linkWindow` = 160 s (`sm/adapter/link.go:21`).** It is a backstop for a hung library or a lost cancel, not the link's real limit.
  The library ends the provisioning socket after 120 s (`provisioning.go:94`, `provisioningWindow`) and Distill ends a Signal link after
  130 s (`LinkedDeviceDefaults.LinkExpirySignalSeconds`). A link confirmed near the 120 s mark still needs the confirm socket, the
  adapter's up to 10 s drain (`provisioningDrain`) and a 5 s reload (`reloadWait`), about 135 s; 160 s lies above that and above
  Distill's 130 s, so the window never cuts a link that the library or Distill would still let finish. The value was chosen with that
  margin; no other reason is recorded in code or commits.
- **`sink.SetTripwire` in `cmd/distill-sm/main.go`.** It armed `core/logsink`'s tripwire, which reads only the WhatsApp logger path
  (whatsmeow's send log). signalmeow never logs through it, so for `distill-sm` it guarded nothing; the Signal tripwire is the
  adapter's (`zbridge` + `netfilter`, same `trip` function). Removed with the 2026-12-07 logsink split (below), together with the
  test that fired it through the WhatsApp logger.
- **After `loggedOut` the keys stay (final review, 2026-12-06).** signalmeow only forwards `SignalConnectionEventLoggedOut`
  (`receiving.go:232-236`) or `events.LoggedOut` (`keys.go:642`); it deletes nothing. The adapter only reports `Terminal(loggedOut)`
  (`sm/adapter/connection.go`, `handler.go`), and the engine writes `bye` and exits 0 (`core/session/connection.go` `onTerminal`). So,
  unlike `contract/helper-contract.md` section 4 ("the helper deletes its store's device keys (its library does)"), the account's root
  secrets (AccountEntropyPool, MasterKey, backup keys) and the session keys stay in the encrypted store. Distill (read in this
  worktree, `Klacks.Distill.Api/Infrastructure/LinkedDevices/HelperSupervisor.cs`): on the `loggedOut` state line `OnStateAsync` sets
  `slot.DeleteLinkAfterEnd` to the link id **only if** `TryReadSecret` can read the account's protected secret, and marks the account
  "needs sign-in"; `OnEndedAsync` then deletes that link folder (`HelperStoreFolders.DeleteLink`) once the helper process has ended.
  If the secret cannot be read, the folder stays until the account is removed (`DeleteAccount`) or a new link succeeds
  (`DeleteOtherLinkStores`). The contract sentence is wrong for Signal; correcting it is a contract change, not done here.
  **Fixed 2026-12-07 (owner decision):** the contract sentence now says which library deletes the keys, and the supervisor keeps
  the link id it started the helper with (`HelperSlot.LinkIdUsed`), so it deletes the link folder after `loggedOut` also when the
  secret has become unreadable (test `Logged_out_deletes_the_store_folder_also_when_the_secret_has_become_unreadable`).

### Security fix round (2026-12-06, signalmeow `febc9a6`, read in the module cache)

- **Fail closed on an unknown log shape (M1).** A `"Sending WS request"` line whose `request_verb` or `request_path` is missing, renamed or
  of another type reaches the tripwire with an empty verb or path (on a JSON decode failure the bridge re-reads only `message`), and
  `ForbiddenRequest` answers Stop for an empty verb or path. A line that decodes neither fully nor as `{"message"}` is judged by its raw
  bytes: if it contains `Sending WS request`, the tripwire gets empty values and stops it. `zbridge/pin_test.go` reads the pinned library source through
  `go list -m -json go.mau.fi/mautrix-signal` and requires exactly two `Msg("Sending WS request")` sites (`web/signalwebsocket.go:590,597`)
  each with `Str("request_verb", ` and `Str("request_path", ` in its 8 preceding lines (the same fields at `:497-498` belong to
  "Received WS request" and do not count), `Msg("Sent keepalive")` (`:416`), `Msg("Recovered from ping error")` (`:414`),
  `Stringer("sender_name", ` (`receiving.go:538`, a context field) with `Msg("Decrypted message")` (`:548`),
  `Msg("Decryption error with known sender")` with `Stringer("sender", ` (`:493-499`), and `Str("websocket_type", "authed")`
  (`client.go:127`).
- **Liveness (M2).** The capabilities PUT is **not** sent on every connect: the goroutine at `receiving.go:265-288` waits once on
  `initialConnectChan`, which is closed and set to nil at the first combined "connected" (`:219-226`). So it is sent once per
  `StartReceiveLoops`; the adapter starts a fresh client per generation (Task 9 notes), so once per generation. The channel is closed
  before the status is sent to the status channel, so the PUT can be logged before the adapter sees "connected". The adapter therefore
  resets its "allowed request seen" flag when it starts a generation, sets it on every Allow verdict, and arms one check on the
  generation's first "connected": if no allowed request was seen 30 s later (`livenessWait`), it writes `protocolError` and trips
  (exit 5). A stale generation or a closed adapter ends the check. When the wait ends while not connected, the check is disarmed and the
  next "connected" of the same generation arms it again (a re-armed window): `pushOutgoing` (`web/signalwebsocket.go:160-177`) blocks on the unbuffered
  send channel, which survives reconnects (closed only at `:211`), so the PUT is written (and logged) on the next connection; a request
  older than 1 minute is dropped by the write loop (`:580-583`), and `sendRequestInternal` retries a nil response up to 3 times with a
  new `RequestTime` (`:663-700`). A re-armed window that passes without an allowed request restarts the loops through the
  restart limiter instead of tripping: the PUT can be lost in the reconnect race and its retries dropped as too old before they are
  logged (`:580-583,684-697`); the fresh client sends it again under a first window of its own. Only a first window that passes
  without an allowed request trips. The context chain is read: `StartReceiveLoops` passes its ctx logger to `startWebsocketsInternal`
  (`receiving.go:111-114`), `connectAuthedWS` adds `websocket_type` to it (`client.go:126-131`) and `writeLoop` logs through
  `zerolog.Ctx` of the loop context (`web/signalwebsocket.go:379,558`).
  **Open limit:** the check judges only a generation that lives 30 s after its first "connected". A drain-mode connection ends 5 s
  after the queue is complete (`core/session/config.go` `DrainQuiet`) or at the command's `maxSeconds`, so a helper used only in drain
  mode with short drains is never judged; only stay-mode connections and drains longer than 30 s are.
- **Provisioning (L3).** `sm/guard/provisioning_test.go` requires the fourth argument (`allowBackup`) of every `PerformProvisioning` call
  to be the predeclared `false` and that `false` is never redeclared.
- **No foreign SQL driver (L4).** The same file runs `go list -deps ./cmd/distill-sm` for the runner's platform and refuses
  `github.com/mattn/go-sqlite3`, `github.com/lib/pq` and `github.com/jackc/pgx`.
- **Memory buffer proof (L5).** The canary search in the store file bytes was dropped: the file is adiantum-encrypted, so the search
  passed whether or not the canary was written. The row counts (control put writes a row, the swapped buffer leaves the table empty,
  also after a reopen) are the proof.
- **Windows test cleanup.** Three adapter tests registered `t.Cleanup(a.Close)` before `t.TempDir()`; cleanups run last in, first out,
  so the directory was removed while the store was still open, which Windows refuses. Test-only: production ends by `Close` (which closes
  the store) or by process exit on a trip.

### Task 11: sm-build with the helper binary (run 47689898767, 2026-12-06, main `35ca4846`)

All eight builds and `compare` green: vet, `go test ./...` (`-race` on Linux) including `sm/guard`, clean-tree checks, no
`mattn/go-sqlite3`, `vcs.modified=false`, smoke `hello`/`bye`, `distill-sm` and `sm-probe` bit-identical per target.
Example linux-amd64: `bin_sha256=3abd14be6e2a9d3809b4dc68df4549d322ca51318ce0188ae49a41d82fa947c9`,
`probe_sha256=d7955d4f6503d67634c6ad548fcc1b281c97f3f5c449ce39291634f5bfb7542b`. The previous run 47685788572 was red on Windows only
(test cleanup order, fixed).

## 2026-12-07 logsink split (plan B, task B0)

- Moved from `core/logsink` into the new package `wa/walog`: the whatsmeow logger bridge (`walog.New(sink)`, before
  `Sink.WhatsAppLogger()`), the send tripwire on the `Send` sub-logger, `ForbiddenOutgoing` and `SilenceLibsignal`, with their tests.
  `core/logsink` keeps the neutral sink and `SetTripwire`, plus a new accessor `Tripwire()` that `wa/walog` reads at every outgoing
  node (late binding as before: the logger may be built before the tripwire is set). Codes, log lines and exit 5 are unchanged.
- `core/logsink` imports no library any more (`encoding/json`, `io`, `sync`, `time`), so its `ReflectiveImportExcuses` entry is gone;
  `wa/walog` imports `whatsmeow/util/log` and `libsignal/logger` but no reflective package.
- `distill-sm`: `sink.SetTripwire(trip)` removed (it guarded nothing for Signal). `go list -deps ./cmd/distill-sm` lists neither
  `go.mau.fi/whatsmeow` nor `go.mau.fi/libsignal`; after `go mod tidy` `sm/go.mod` no longer requires them, `sm/go.sum` keeps their
  checksums because the test of `core/sqlitestore` (a package of the replaced root module in the sm module's `all`) imports
  whatsmeow's store.
- Root module: the module set of `go list -deps ./cmd/...` is identical before and after (the package set gains only `wa/walog`), so
  the helpers' licence notices are unchanged.

## 2026-12-07 Rust crate notices (plan B, task B2)

- `sm/scripts/rust-notices.mjs` lists the crates with `cargo tree -p libsignal-ffi -e normal,no-proc-macro --target <triple>
  --locked --offline` per triple (the same command shape as `build-linux.sh:94`/`build-windows.ps1:147`), not with
  `cargo metadata --filter-platform` as the plan said: `cargo metadata` unifies features over the whole libsignal workspace and
  pulls in the Java and Node bindings. Build dependencies and proc macros are left out: they are not linked, and cargo resolves
  them for the host, so a list with them would differ between hosts (review 2026-12-07: `winapi` via the build-only `fslock`).
  `cargo metadata` only supplies licence, repository and directory. Two arguments (checkout, output); cargo, rustup and the
  registry come from the environment.
- The Rust standard library is linked into every staticlib and is not in `cargo tree`: the script adds it from the pinned
  toolchain's `share/doc/rust/COPYRIGHT-library.html` (as text; `rustc --version` must equal `rust_version` of `pins.txt`).
- Licence files are read up to depth 5 below each crate, skipping `googletest`, `benchmark` and `wycheproof_testvectors`:
  `boring-sys` then carries `deps/boringssl/LICENSE` and `deps/boringssl/third_party/fiat/LICENSE` (fiat-crypto, compiled into
  libcrypto by `crypto/curve25519/curve25519.cc` and `crypto/fipsmodule/ec/p256.cc.inc`; the BoringSSL LICENSE does not cover it).
- Result at libsignal v0.106.1 (`pins.txt`, WSL checkout `~/dsm/src/libsignal`): 212 entries (210 crates, "libsignal", the
  Rust standard library 1.98.1), 3.6 MB, byte-identical over two runs, no absolute paths. No crate directory and no upstream
  repository of the stored crates has a NOTICE file (review 2026-12-07).
- 19 crates are published on crates.io without any licence file (libcrux family, hax-lib, hpke-rs, mp4san family, pbjson,
  pbjson-types, tonic-prost, dyn-clonable). Their texts come from the upstream repository at the commit of their
  `.cargo_vcs_info.json`, nearest folder from the crate path up to the root; stored under `sm/notices/rust-upstream/` with
  `rust-upstream.json` (commit, git blob id and SHA-256 per file; a file from another commit needs a note). Fetched with
  `--fetch-upstream` (GitHub API, redirects followed); `--verify-upstream` fetches all again and compares (12 files ok on
  2026-12-07). CI and normal runs read only these committed files. Moved repositories: hacspec/hax → pereq-dev/hax,
  cryspen/libcrux → celabshq/libcrux, privacyresearchgroup/mp4san → signalapp/mp4san, hyperium/tonic → grpc/grpc-rust.
- `hpke-rs` and `hpke-rs-crypto` 0.7.0 declare MPL-2.0, but celabshq/libcrux at `c5fb80f` holds only Apache-2.0 and MIT texts.
  They carry the standard MPL-2.0 text from spdx/license-list-data v3.29.0 (`31ba1a5`), with a note naming the source location
  (MPL 3.2(a)).
- Drift check: sm-build, job linux-amd64 replica 1, after the build: `cargo fetch --locked` (all platforms), the script, then a
  comparison; on a difference the job prints the changed `name@version` lines and uploads the generated file (artifact
  `rust-crates`), which is authoritative because the committed file was made on an aarch64 host.

## 2026-12-07 native runtimes and the notices file (plan B, task B3)

- Windows: `build-windows.ps1:178` links `libc++.a`, `libunwind.a` and `libwinpthread.a` statically; every mingw program also
  carries the MinGW-w64 runtime (CRT startup, libmingwex). Notices from the pinned llvm-mingw 20261202 archives
  (`sm/notices/native.json`, texts in `sm/notices/native/`): the root `LICENSE.TXT` (LLVM, Apache-2.0 WITH LLVM-exception,
  covers libc++, libc++abi, libunwind and compiler-rt), `COPYING.MinGW-w64-runtime.txt` (the file mingw-w64 itself names for
  binaries) and `COPYING.winpthreads.txt` (MIT). Read from the x86_64 archive (`89853ce…`) on 2026-12-07; inside it the
  x86_64 and aarch64 target folders hold identical files. The aarch64 archive is checked only by sm-build (step "native runtime
  notices", replica 1 of both Windows targets, file under `C:\dsm\tc\llvm-mingw_<arch>\` against `native.json`).
- Linux: the dynamic libraries are system libraries (not shipped, no notice); sm-build prints them with `readelf -d` (step
  "dynamic libraries"). The WSL aarch64 build of 2026-12-05 needs libm, libstdc++, libgcc_s, libc and ld-linux (no libz); sm-build
  47806413771 (2026-12-07, main `f9d28aa8`) shows the same set on linux-amd64 and linux-arm64: ld-linux, libc, libgcc_s, libm,
  libstdc++. The same run passed the Rust drift check on amd64 (the aarch64-made `rust-crates.json` is identical) and the
  native runtime check on both Windows archives. Statically linked parts on Linux need no notice: libgcc.a and crtbegin.o fall
  under the GCC Runtime Library Exception, glibc's crt1.o/crti.o under glibc's own link exception. compiler-rt objects also sit
  in the Linux `libsignal_ffi.a` (inside Rust's compiler_builtins, covered by the Rust standard library entry; the LLVM
  exception waives attribution for object code).
- `scripts/generate-third-party-licences.mjs` (helpers part) now also reads `rust-crates.json` and `native.json` (the hash of each
  native text is checked), adds them to `helpers.txt` and the catalogue, and writes `sm/THIRD-PARTY-NOTICES.txt`: a header with
  the AGPL-3.0-only licence, the source URL and the libsignal and mautrix-signal pins (no Distill commit: the file is committed,
  the commit of a build goes into the release notes), then libsignal and mautrix-signal, the Go standard library and Go modules
  of distill-sm, the Rust crates and the Rust standard library, the Windows-only runtimes. Go modules now also carry `PATENTS`
  files (golang.org/x/*, protobuf; open since B1). Crates with bundled foreign code carry an explicit label (see the
  review note below). Sizes: notices file 3.7 MB,
  `helpers.txt` 3.8 MB, catalogue 2.5 MB (was 0.46 MB; most of it is the Rust standard library's COPYRIGHT-library).
  Deterministic over two runs; the web and server parts of the catalogue are unchanged.
- Review of B3 (2026-12-07): Go licences are now read from every linked package folder up to the module root:
  `lukechampine.com/adiantum/internal/xchacha` has its own MIT licence (Andreas Auernhammer), linked by distill-wa and distill-sm.
  `github.com/ncruces/go-sqlite3-wasm/v6` is SQLite translated with wasm2go; its build (`build/build.sh`, `-ffreestanding
  -nostdlib`) uses no wasi-libc but the minimal C library of `github.com/ncruces/wasm2go` v0.4.22 (`libc-gen/c`, MIT, Nuno
  Cruces), plus stb_sprintf and Doug Lea's malloc (both public domain); the wasm2go licence is added from
  `scripts/third-party-licences/upstream/ncruces_wasm2go.txt` with a note. The notices file lists only the distill-sm versions
  and programs of each module (no "Used by" for Go; Rust crates linked only into Windows or Linux builds are marked), the
  "bundled code" label is an explicit list (boring-sys, ring) instead of a guess, and the Go standard library carries `PATENTS`.

## 2026-12-07 release draft (plan B, task B4)

- `sm-build` takes the input `release_tag` (`distill-sm-vYYYY.MM.N`). With it, replica 1 of every target uploads its helper as
  artifact `bin-<target>`; the job `draft` runs only when every build and the replica comparison succeeded, checks each binary
  against the compared `bin_sha256`, writes `SHA256SUMS`, adds `THIRD-PARTY-NOTICES.txt` and creates a GitHub release draft
  (`--draft --latest=false --target <commit>`). Nothing is published and no tag exists until the owner publishes the draft.
- Guards: the tag format is checked first in `check` and again in `draft`; an existing release (draft or published) or git tag
  with that name stops the job (the release list is read fail-closed, GitHub allows several drafts with one tag name); after
  creating, the job requires a draft with exactly 6 assets and deletes its own incomplete draft on failure. Release runs have
  their own concurrency group and are not cancelled by a later dispatch.
- Release assets carry no executable bit: the server install has to `chmod +x` the linux binary.
- The notes link to the source tree at the commit (the repository is public, checked 2026-12-07).

## 2026-12-07 server release with distill-sm (plan B, task B5)

- First draft: `distill-sm-v2026.12.1` from sm-build 47809866040 (commit `52707d7f`), 6 assets. `gh release download` finds a
  draft by its tag (gh 2.85, owner account); the downloaded files match `SHA256SUMS`, the notices match the committed file.
- `deploy/distill-sm.pin` pins tag, `sha256` of `distill-sm-linux-amd64` and `notices-sha256`. `deploy.ps1` reads the pin of the
  commit it builds, `build-release.sh` checks both hashes again, `install-release.sh` checks the binary against `RELEASE` and
  writes the Signal lines into `release.env` only when `RELEASE` names the helper (older archives keep installing).
- Sandbox check on the Hostinger runner (systemd 255): the CI binary under `systemd-run` with `DynamicUser=yes` and every
  hardening property of `distill-api.service` answers hello and bye, exit 0. Started directly as the unit's main process it ends
  with 3 (protocol fault) at once: the helper is a session leader there and `setpgid(0, 0)` in `lifetime.Prepare` fails with
  EPERM. Under the API it is a child process, so the probe ran it below `/bin/sh -c`. Any launcher that starts a helper as its
  own unit or with `setsid` would hit the same exit 3 (applies to distill-wa as well).
- A server whose installed `distill-install-release` predates this change writes no Signal lines (the helper stays off) until
  `deploy/server-setup.sh` is run once more.

## 2026-12-07 bump procedure and monthly report (plan B, task B7)

- `docs/bump.md` is the checklist for whatsmeow, mautrix-signal/libsignal, Go patches and shipping a new `distill-sm`.
- `.github/workflows/helpers-bump-report.yml` (first of the month, 06:00 UTC, and by hand; `contents: read`, only
  `GITHUB_TOKEN`) writes a table and fails when the pinned mautrix-signal commit is older than 30 days and a newer one exists, or
  when the release in `deploy/distill-sm.pin` was built more than 45 days ago. The age comes from the pin's `built` line, not
  from the GitHub release: a draft is invisible to a read-only token.
- Local trial run on 2026-12-07 (Git Bash, the owner's token): whatsmeow `3fe87b230cba` → `f9f3b1a41006` newer; mautrix-signal
  `febc9a661a62` (9 days) → `a4e7a61c1e2c` newer; libsignal v0.106.1, newest tag v0.109.1; Go 1.27.4 current; release 0 days. Exit 0.

## 2026-12-07 first monthly bump (whatsmeow `f9f3b1a`, mautrix-signal `a4e7a61`, libsignal v0.109.1)

Read in the module cache (`go.mau.fi/mautrix-signal@v0.2611.1-0.20261205193840-a4e7a61c1e2c`), compared with `febc9a6`. The
Signal sections above keep their `febc9a6` line numbers; the shifts below map them to `a4e7a61`.

- **F3 provisioning, new step.** After the phone scanned the code the library sends `StateProvisioningProcessingResponse` with
  `AllowContinue` (`sync.OnceFunc` that closes a channel, `provisioning.go:365-376`) and waits for it at most 10 s or until its
  context ends; only then does it answer the provisioning request with 200 (the same write as before, no new send). The adapter
  calls `AllowContinue` while the link context is live and never for a cancelled link (`sm/adapter/link.go`, `onProvisioning`).
  Before the fix the new state would have failed every link as `networkRefused`.
  The guard refused the call at first ("copy of library field ...AllowContinue": it cannot see into a library closure). It is now
  allowed only as the function of a call through `guard.CallableLibraryFuncFields` (one entry, `TestOnlyAllowContinueMayBeCalled`);
  a copy stays a finding (`bypass.go:97`). Re-read what `AllowContinue` does on every bump.
  `confirmDevice` has a new invariant `panic` when `hasE164` is true and PNI keys are nil (`provisioning.go:471-474`); the keys are
  generated whenever `hasE164` is true (`:178,194-195`), so it is unreachable; if it fired, the helper process would end without a
  protocol line.
- **F7 automatic sends, new path.** A `SyncMessage.PniChangeNumber` from the phone (`receiving.go:752-757`,
  `handlePNIChangeNumber` `:938-981`) rewrites the local store in one transaction (`store/device.go:140-194`: deletes PNI pre-keys
  and kyber pre-keys, stores the new signed and last-resort key, saves the PNI identity, `PutDevice` with the new `Number`), clears
  the group credentials and starts `CheckAndUploadNewPreKeys(PNIPreKeyStore)` (`GET`/`PUT /v2/keys?identity=pni`). `PUT /v2/keys`
  is allowed already (`sm/zbridge/rules.go`, `allowedRequests`); the store write is local, of the same kind as session writes.
  After a number change `self.phoneLast2` from the link stays stale until the next start.
- **Store interface.** `IdentityKeyStore` gained `RecordReceivedIdentity`; the helper implements no libsignalgo store interface
  (only `store.EventBuffer`), the library's `sqlIdentityStore` returns nil. Nothing to add.
- **No new stdout writers, no new `SendRequest`/`SendHTTPRequest`/`OpenWebsocket` calls** in the added library code; `go.mau.fi/util`
  `42f343a` → `5cfd6c8` adds none either. The only new goroutine is the PNI pre-key upload above.
- **Line shifts `febc9a6` → `a4e7a61`.** `provisioning.go`: `PerformProvisioning` 88 → 93, timeout 95 → 100, provisioning socket
  97-101 → 102-106, `PutDevice` 244 → 249, `allowBackup` 319-322 → 324-327, raw writes 335,361,480 → 340,378,500, capabilities PUT
  386 → 403, `Unlink` 393-399 → 410-416, link-confirm socket 423-427 → 440-444. `receiving.go`: unchanged up to 654, +6 from 655
  (contacts blob 810 → 816), +52 from 938 (PNI identity fetch 956-965 → 1008-1017, `sendDeliveryReceipts` 1117 → 1169).
  `groups.go`: `fetchGroupWithMasterKey` 660 → 650. `web/signalwebsocket.go` unchanged (the `zbridge/pin_test.go` sites hold).
  The comments in `sm/adapter`, `sm/netfilter/rules.go` and `sm/zbridge/rules.go` name the new lines.
- **libsignal v0.109.1** (`10415b1`), Rust 1.98.1 unchanged, boring `signal-v5.4.0` (was 5.3.0). `sm/notices/rust-crates.json`:
  218 entries (was 212); new crates aes-gcm, ciborium(-io, -ll), half, hax-lib 0.5.0 (Apache-2.0, MIT or BSD-3-Clause), version
  bumps of boring(-sys), tokio-boring, curve25519-dalek, ctutils, pin-project-lite, snow, spqr (AGPL-3.0-only, as before); none
  without a licence file.
- **`source_date_epoch`** is now the commit time of the mautrix commit as `bump.md` says (1796499520); the earlier value
  1764806400 was a fixed date, so binaries differ from earlier builds even where the code did not change.
- **WhatsApp, whatsmeow `3fe87b2` → `f9f3b1a`.** The diff touches only `download*.go` (unencrypted-media check, new
  `MessageHistoryBundle`/"group-history" media type) and `CreateGroup` (`member_share_group_history_mode`); the WhatsApp helper
  calls neither, nothing recorded above changes. The comments that say "whatsmeow 3fe87b2" name the version the code was read at.
- **Contract fixtures** keep their sample `libraryVersion` strings (see `bump.md`, step 4).
