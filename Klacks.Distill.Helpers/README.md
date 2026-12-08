# Klacks Distill Helpers

Listening-only helper programs, part of Klacks Distill: they live in the folder `Klacks.Distill.Helpers/` of the `Klacks.Distill`
repository and the binaries are built from this folder. Built: `distill-wa` (WhatsApp, whatsmeow) and `distill-sm`
(Signal, signalmeow with Signal's libsignal; its own Go module in `sm/`, see `sm/README.md`). Each one stays inert until the user links an account; it then acts as an extra device of that account and delivers
only messages addressed to the owner to Distill over stdin/stdout (contract: `contract/helper-contract.md`). Licence: AGPL-3.0-only.

Not affiliated with, endorsed by or sponsored by WhatsApp, Meta or Signal.

## The listening-only guard and its limits

`go test ./guard/` walks the typed syntax trees of the helper's own code (`core`, `wa`, `cmd`, once for each of windows/arm64,
windows/amd64, linux/amd64 and linux/arm64) and fails on every library function that is not on the allow-list
(`guard/allowlist.go`), on link, unlink and forget functions outside the one function that may call them (compared by package and
receiver type, not by name alone), on library fields and package variables that are assigned (or addressed, or set in a literal)
with anything but the allowed value, and on `reflect`, `unsafe`, `plugin`, `go:linkname`, dot imports of a library, file writers
(`os.Create`, `os.WriteFile`, `os.OpenFile`, `os.CreateTemp`, `os.MkdirTemp`) and process starts (`os/exec`, `os.StartProcess`).
The library is `go.mau.fi/whatsmeow`, `go.mau.fi/libsignal` and `go.mau.fi/util`; a new `go.mau.fi/` or `maunium.net/` module in
`go.mod` that no prefix covers fails a test. Further tests keep the surface closed:

- a closed list of imports per package (`guard/imports.go`): a new import, also of the standard library, fails until it is added
  by a reviewed change, and a stale entry fails too;
- the exact list of the interfaces the helper declares, and a proof that no library type (value or pointer) satisfies any of
  them, so the library cannot be reached through an own interface;
- no `import "C"`, assembly, C or `.syso` file anywhere in the repository (read from the disk, because with `CGO_ENABLED=0` a
  cgo file never reaches the type checker);
- no `replace` directive except the Signal helper's replace of the own module, and no `vendor` folder;
- no package that imports a library package (outside the data packages) together with `encoding/json`, `encoding/gob`,
  `encoding/xml`, `encoding/asn1`, `reflect` or `unsafe`, which could write a library value's fields without naming them
  (`json.Unmarshal(b, cli)`); no package needs an excuse (`ReflectiveImportExcuses` is empty since the 2026-12-07 logsink split).

The guard also refuses the ways around those checks that a review found: a library value converted to an interface that is not
the library's own (also as a type argument for a constraint with methods, or by a type assertion to such an interface), field
writes in parentheses, through a dereference, in a range clause or as an increment, a value with the right text but another type
or constant value (a local `false`), a copy of a library package variable that shares state, a method called on one
(`web.SignalHTTPClient.Get`), the same through a field of a library object (`cli.GRPC.AuthConn.Invoke`,
`cli.WebSocketHeaders.Set`, a copy of either, a type assertion on it, a copy of a whole client through `*cli`), a read of the
previous HTTP transport anywhere but as the `Base` of the helper's own filter, build constraints outside the release platforms,
directories the go tool leaves out of `./...`, and a `go.work` or `vendor` folder.

The guard cannot see a library value passed as `any` to code that calls its methods by itself (`fmt` calling `String`), a value
the library itself hands out inside an interface, a function value of an allowed library method stored and called elsewhere, nor
what an allowed field value does (the helper's own HTTP filter and event buffer have their own tests). It lets the helper read
library data as plain values, credentials included (`cli.Store.Password`, the keys of the device data): own code with `net/http`
could build authenticated requests from them past the library, so the review of the HTTP filter and the Signal adapter checks that
no own package does. A library value handed as `any` to a reflective decoder in a package without a library import is not seen
either. It cannot see what the
library does internally or by itself (receipts, retry requests, peer messages, the active signal, pre-key uploads, the daily
report, app-data requests, the group query below), nor code reached through cgo, which the WhatsApp helper does not use. The
supervised run covers the library's own sends. For the Signal helper see "The guard under cgo" below.

## What the WhatsApp helper tells you (statement S1)

"Distill links to your WhatsApp account as an extra device using an unofficial open-source program (whatsmeow). It never sends
messages, read receipts, reactions, typing or an online status, and your contacts see nothing of it. Like every linked device it
confirms to WhatsApp's servers that messages arrived (WhatsApp's apps do not show this confirmation to the sender), exchanges keys
with WhatsApp and with your phone, sends a small status report to WhatsApp once a day (and again each time the helper restarts),
asks WhatsApp for the name of a group when one of its messages arrives (a query, not a message, at most once per group per day),
and logs in briefly every 15 minutes.
WhatsApp can recognise that it is not one of its own apps and may restrict or ban your account; using an unofficial client is
against WhatsApp's terms whatever Distill does. While Distill is connected, your phone may not show notifications."

In detail, besides what Distill asks for, the WhatsApp library itself sends, as every linked device does: a delivery receipt for
each message it decrypted (sent as "inactive", which WhatsApp's apps do not show to the sender); a retry request when a message
cannot be decrypted; messages to your own phone only (peer messages) to request encryption keys for contacts and app data; a
receipt that the history-sync notice arrived (Distill never downloads history); an "active" signal once per connection and, when
the supply runs low, encryption pre-key uploads to WhatsApp's servers; a daily status report (unified session; the library
remembers only in memory when it last sent it, so it goes out again at every helper restart); and requests for
app-data updates. Besides what the library does by itself, the helper asks `Client.GetGroupInfo` for the display name of a group
whose message it delivers: an info query (`iq`, namespace `w:g2`, type `get`, addressed to the group) to WhatsApp's servers, not a
message and not visible to anybody in the group. The helper asks at most once per group per 24 hours, and again after 10
minutes when a query failed; its memory of this is in memory only, so each group is asked once more after every helper restart.
It never sends presence (online or typing), read receipts, reactions or messages to anyone else, by itself or
on Distill's request. The supervised run (R6) measures what a sender sees while your phone is offline.

A runtime tripwire is the safety net behind that sentence: the library logs every node it is about to send before it writes the
frame, and the helper reads that log call in memory only. If the node is a presence, a chat state, a read or played receipt or a
message that is not a peer message to your own phone, the helper writes the code `protocolError` and ends with exit code 5; the
node is never logged or kept. It is not a proof (the guard and the supervised run are); a library update must repeat the check
that every frame after the handshake goes through that one function (`docs/facts.md`, Task 19).

## What the Signal helper tells you (statement S2)

"Distill links to your Signal account as an extra device using an unofficial open-source program (signalmeow with Signal's
libsignal), which names itself honestly to Signal's servers. It never sends messages, read receipts or typing, and it never
searches your contacts by phone number. It tells Signal's servers that messages arrived, and the people who write to you see
'Delivered' as soon as Distill has received the message, also while your phone is off. It may fetch the profile name of someone
who writes to you and the name of a group. Your phone keeps notifying you as before. Signal says use outside its own apps is
unsupported and can unlink or block this device at any time."

Not affiliated with, endorsed by or sponsored by Signal or Signal Messenger LLC.

Everything below comes from reading the pinned library source (mautrix-signal `a4e7a61`, `docs/facts.md`, section "Signal") and
from the helper's own tests. Nothing has been run against Signal's network yet: the "Delivered" timing, the phone's
notifications and the redelivery after a refused message or a crash are measured only by the supervised run with a second phone, which is still
open. The user agent is the library's own (`signalmeow/0.1.0 libsignal/<version> go/<version>`). The device is linked by QR only
and without the backup capability (`allowBackup` is `false`), so no history from before the link is transferred.

### What the library sends by itself

Besides what Distill asks for, the library itself sends, as part of receiving at all:

- a delivery receipt (`PUT /v1/messages/<sender>`, encrypted like a message) for every data or edit message it handled, plus the
  sender certificate it needs for that and sometimes a key fetch for the sender's devices. It is skipped for probable message
  requests and for blocked direct messages;
- a retry receipt to the sender for every message it cannot decrypt (when the error is retriable), and a reply to a retry receipt
  that someone else's device sent;
- the device's capabilities (`PUT /v1/devices/capabilities`), once each time the helper starts its receive loops (not on every
  reconnect of the library);
- a pre-key check at that same start and then every 36 to 60 hours, and an upload of new pre-keys when the supply runs low;
- a storage-key request to your own devices at that same start while the store holds no master key (so again after every restart
  of the receive loops until the key has arrived);
- a storage-service sync (reads of the manifest and of records) when your phone announces new keys or a new storage manifest;
- a fetch of your own PNI identity key;
- the download of the contacts blob after your phone sends a contacts sync (the helper never asks for one:
  `SyncContactsOnConnect` stays `false`);
- a WebSocket ping every 30 seconds.

Profile and group fetches are never automatic; the helper asks for them itself, see below. This list rests on the cited reads and
greps; it is not a proof that no other path exists.

### "Delivered"

The receipt above is Signal's ordinary "Delivered" mark. The sender sees it as soon as the helper has handled the message, also
while your phone is off. For a message that Distill notes, the helper answers the library only after Distill has stored the note
(`ack`), so the receipt follows Distill's commit. A message the helper does not deliver (group chatter, reactions,
a group message of a blocked sender) is handled at once, so its sender also sees "Delivered" at once. The read mark never goes
out.

### Names

The sender's name is taken from the local store first (contact name, nickname, profile name). Only when the store has no name the
helper fetches the profile (`ContactByACI`), at most once per sender per 24 hours. A group's name is read with `RetrieveGroupByID`
(a group credential request, `GET /v1/certificate/auth/group`, over the WebSocket, then an HTTPS read of the group from Signal's
storage server), at most once per group per 24 hours, and again 10 minutes after a failed read. These limits are kept in memory
only, for at most 4096 senders and 4096 groups; beyond that the memory starts over, and after every helper restart too, so each
sender and group can then be asked once more. A name
that looks like a phone number is dropped; a phone number is never shown.

### When a message can be lost (L5)

The library keeps the decrypted text and the "already processed" mark of each message in an event buffer. The helper replaces the
library's buffer (a table in the store) with one in memory only, after every load of the device, so no message text reaches the
disk, also not encrypted. The buffer holds at most 4096 entries; when it is full, processed entries are dropped first.

- Distill refuses a message (`nack`) or misses the 30-second deadline while both processes live: the helper does not answer the
  server, so the message should stay queued there, and the helper restarts its receive loops (at most once every 5 minutes) so
  that the server is expected to send it again; it is then decrypted from memory. That the server does resend is read from the
  library, not measured (supervised run).
- The helper or Distill crashes or restarts between decryption and Distill's commit (or the entry was dropped from the full
  buffer): the redelivered message can no longer be decrypted, because the key it needed was already used. The library then sends
  a retry receipt, and the message comes back only if the sender's device re-sends it. If it does not, the message is lost to
  Distill (your phone still has it). How often this happens is measured in the supervised run (R10).

### Tripwire and HTTP filter, as built

The library has no single place where every send passes, so the helper watches the two routes it can and leaves the rest to the
static guard.

Prevented (stopped before anything leaves the machine):

- **HTTP.** Both library HTTP clients get the helper's own transport. A request passes only when scheme, host, method and path
  are on the allow-list (exact paths, except two prefixes: the storage manifest versions and `/attachments/` on the three CDN
  hosts): the provisioning and chat WebSocket handshakes, the storage manifest and record reads, the group read, and CDN
  downloads. Everything else (contact discovery by phone number, uploads, group history,
  profile writes …) is refused before it leaves; the helper writes `protocolError` and ends with exit code 5. The upload client
  refuses everything.
- **WebSocket requests.** The library logs every request (verb and path) before it writes the frame; the helper reads that line in
  memory, keeps nothing of it, and decides before the write. It stops the helper (`protocolError`, exit code 5) on a forbidden
  path (multi-recipient sends; everything under `/v1/directory`, `/v2/directory`, `/v1/attachments`, `/v4/attachments`,
  `/v1/sticker`, `/v1/payments`, `/v1/challenge`, `/v1/accounts`, `/v1/archives` and `/v1/backup`; profile writes; everything
  under `/v1/devices` except the capabilities and the helper's own unlink) and on `PUT /v1/messages/<dest>` when `<dest>` is
  neither your own account nor an account that wrote to you (or whose message failed to decrypt) in the last 10 minutes. This
  is a list of forbidden paths, not an allow-list: a request on a path that is on neither list (for example `GET /v2/config`,
  which the library never calls by itself) only writes a warning code (`libraryWarning`) and goes out.
- **Unknown log shape.** If a library update changes the log line (a missing, renamed or retyped verb or path field), the request
  is judged with an empty verb or path and stops the helper (fail closed). A test reads the pinned library source and fails when the log
  lines the tripwire relies on change.
- **Unreadable line.** A log line that does not decode but contains the text `Sending WS request` is treated like a request with
  an empty verb and path, and stops the helper.

Detected (afterwards):

- **Liveness.** A blind tripwire is detected within about 30 seconds of a connect; it does not stop anything already sent. The
  library sends the capabilities request once each time the helper starts its receive loops. 30 seconds after the first
  "connected" of such a start, the helper checks whether the tripwire has seen an allowed request. If not, and the connection is
  up, the tripwire is assumed blind and the helper stops (exit code 5). If the connection is down at that moment, the check waits
  for the next "connected" and runs again 30 seconds later; if that second window passes without an allowed request too (the
  request can be lost in a reconnect), the receive loops are only restarted (at most once every 5 minutes), the helper does not
  stop. Receive loops that end within 30 seconds (a short drain) are never checked.

Not seen at runtime:

- raw writes on the provisioning socket (the link confirmation `PUT /v1/devices/link`), which are not logged;
- which CDN download it is: the filter passes any `GET /attachments/<id>` on the CDN hosts. That only the contacts blob is fetched
  (and no message attachment) rests on the static guard, which refuses the attachment download functions;
- gRPC: the library creates two gRPC channels to `grpc.chat.signal.org` that bypass the HTTP filter. They never dial while idle,
  and they leave idle only when a refused function (`ReportSpam`, `ResolveUsername*`) is called, which the static guard forbids;
  there is no runtime hook, and every pin bump must check again that no automatic path uses gRPC;
- content. A receipt and a message to someone who just wrote look the same on the wire (both encrypted `PUT /v1/messages/…`).
  The tripwire promises only "no sends to strangers". That the helper sends no content rests on the static guard (no send
  function is on the allow-list) and on the supervised run.

### The guard under cgo

The Signal helper links Signal's native library `libsignal_ffi` (Rust, with BoringSSL) through cgo. The guard (`sm/guard`) checks
the helper's own Go code with the same kind of rules as above, but type checking with cgo needs a C compiler for the target, so
it runs on each build runner for that runner's platform only, not for all four platforms on one machine. It sees nothing inside
`libsignal_ffi` or BoringSSL, nor what the Go library does internally. A provisioning test requires `allowBackup` to be the
literal `false`, and a dependency test refuses `github.com/mattn/go-sqlite3`, `github.com/lib/pq` and `github.com/jackc/pgx`.

### What the encrypted store holds

The store is the same kind of encrypted SQLite file as for WhatsApp (one per account) (see the next section), and it holds no message text. It does hold the
account's root secrets that linking hands to every device: the account entropy pool, the master key derived from it, and the
backup keys, besides the identity, session and pre-keys of this device, and the contact and group records that the storage sync
brings. Whoever has the store and its key has the root of your Signal account, not just your notes.

### Other limits

- stderr carries only the helper's fixed codes, but a Go or Rust panic, or an error line of the gRPC library's own logger, can
  still appear there outside those codes.
- Windows: there is no equivalent of the Linux core-file and dumpable switches. Windows Error Reporting can write a crash dump,
  and the page file can hold memory pages; both may contain keys and message text. "No plaintext on disk" does not cover them;
  only full-disk encryption does.
- A group admin's deletion of a message is ignored (the noted preview stays); payments and gift badges in a direct message give
  no note; a reply to your story is noted as a normal direct message; an edit does not update the preview (L7).
- After Signal logs the device out (`loggedOut`), neither the library nor the helper deletes the keys: the helper writes `bye` and
  exits, and the root secrets stay in the encrypted store until Distill deletes the link folder. Distill does that when the helper
  process has ended, also when it can no longer read the account's protected secret; a folder whose deletion fails (a file still
  held open) stays until the account is linked again or removed.
- If a link is cancelled in its last seconds and the library fails after Signal's server already confirmed the device, your phone
  may keep an inactive entry under "Linked devices"; remove it there.

## What the helper keeps on disk, and what it cannot

"The helper writes nothing to disk unencrypted: its store is encrypted and it keeps message text only in memory. The operating
system can still write memory to disk (page file, hibernation file, crash dumps). Only full-disk encryption (BitLocker, LUKS)
covers that."

The helper does not wipe its keys or message text from memory after use: Go's runtime copies and moves memory and its strings
cannot be zeroed, so nothing here claims that. On Linux the helper switches off core files (`RLIMIT_CORE` 0) and the dumpable flag
(`PR_SET_DUMPABLE` 0, so another process of the same user cannot attach or read its memory) as its first action. Windows crash
dumps (Windows Error Reporting) and a privileged reader are not covered.

## Linking by phone number (code) instead of QR

QR is the default. With the 8-digit code WhatsApp validates the device name as "Browser (OS)", so the phone may list
"Chrome (Windows)" (or "Chrome (Linux)") under "Linked devices" instead of "Klacks Distill (read-only)". The code path stays
available as the second choice; the supervised run (R2) measures what the phone really shows.

## Release build

`scripts\build-release.ps1` (PowerShell 7, Go 1.27.4 via `GOTOOLCHAIN=local`) refuses a dirty tree, runs the checks and the guard,
then builds `distill-wa` for windows/amd64, windows/arm64, linux/amd64 and linux/arm64 twice in separate folders with
`-trimpath -buildvcs=true -ldflags='-s -w -buildid='`, `CGO_ENABLED=0`, `GOAMD64=v1`, `GOARM64=v8.0`, and fails when the two
hashes differ. `dist\MANIFEST.txt` holds the commit, the pinned library version and one SHA-256 line per binary;
`scripts\build-release_test.ps1` checks the result (hashes, build settings, library pin, and on Windows ARM64 the start probe).
The binary embeds the commit and its time, so every commit gives other hashes: build at exactly the commit you install. The
CI step "release build hash" prints the SHA-256 of the linux/amd64 binary of the same commit; it must equal the manifest line.
Since the helpers live in the `Klacks.Distill` repository, the commit is a Distill commit: any Distill commit (also one that only
changes the UI) gives other hashes, the clean-tree check covers the whole repository, and the CI runs by itself only for commits
that touch this folder or the contract; for another commit start it by hand (`workflow_dispatch`).

## Installing

On the Distill server the release installs the Signal helper by itself (`docs/deployment.md`, "Supply chain of a release").
On a Windows PC or another own server the simplest way is the command «Hilfsprogramm einspielen» in Distill (dialog "add
account" and the channel setup guide, owner only): Distill downloads the binary for the running system and the notices from the
newest `distill-sm-v…` release, checks them (the release Distill was built with through `sums-sha256` of `deploy/distill-sm.pin`;
a newer release only through `manifest.json` signed by the Distill project, verified with the public key
`deploy/distill-sm-signing.pub` compiled into Distill), never goes back to an older version, and writes them to
`<HelperDataPath>/bin/<tag>/`. That folder belongs to Distill's account, so the write check of design D8 is replaced there by the
checked hash from the trusted source and the pinned handle; no restart is needed. A newer signed release is shown as «Neue Version
einspielen». The command is not offered when `Helpers:Signal:Path` is set. The manual way, for an own path:

1. Download the binary for your system (`distill-sm-windows-amd64.exe`, `distill-sm-windows-arm64.exe`, `distill-sm-linux-amd64`,
   `distill-sm-linux-arm64`), `SHA256SUMS` and `THIRD-PARTY-NOTICES.txt` from the `distill-sm-v…` release of this repository.
2. Check the hash: PowerShell `(Get-FileHash .\distill-sm-windows-amd64.exe).Hash.ToLower()`, Linux `sha256sum -c SHA256SUMS
   --ignore-missing`. It must equal the line in `SHA256SUMS`.
3. Copy the binary and `THIRD-PARTY-NOTICES.txt` into a folder that only administrators can write (Windows for example
   `C:\Program Files\Klacks Distill Helpers\`; Linux owned by root, not writable by others, `chmod 0755` on the binary). Distill
   refuses a binary in a folder the current user owns. Keep the notices file next to the binary.
4. Set `Helpers:Signal:Path` (full path of the binary) and `Helpers:Signal:Sha256` (the hash, lower case) in Distill's
   configuration; as environment variables `Helpers__Signal__Path` and `Helpers__Signal__Sha256`. The WhatsApp helper uses
   `Helpers:WhatsApp:Path` and `Helpers:WhatsApp:Sha256` the same way.
5. Restart Distill.
6. Repeat after every helper release: the old hash refuses the new binary. Signal stops serving an outdated linked device after about
   90 days; Distill warns from day 60, so install every new release.

Distill's dialog "add account" speaks for the server installation, where the helpers come with every Distill update ("missing
in this installation; comes with the next Distill update"). On an own PC or server that update is the manual installation above.

Further:

- Turn on full-disk encryption (BitLocker, LUKS): the store is encrypted, memory and the page file are not.
- The binaries carry no code-signing certificate (the release manifest is signed, the executables are not). Antivirus products and Smart App Control may flag or block them; if the dialog "add account" says that
  the helper did not answer when it started (`NoHello`), check that first and never work around it.
- Licence: the helpers are AGPL-3.0-only. `THIRD-PARTY-NOTICES.txt` of `distill-sm` lists every Go module, Rust crate and
  runtime linked into it with its licence text; the WhatsApp helper's notices are in Distill's licences page
  (`Klacks.Distill.Ui/src/assets/licences/helpers.txt`). The corresponding source is this repository at the commit named in the
  release notes, with the pins in `sm/scripts/pins.txt`.
