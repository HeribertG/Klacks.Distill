# Klacks Distill Helpers

Listening-only helper programs, part of Klacks Distill: they live in the folder `Klacks.Distill.Helpers/` of the `Klacks.Distill`
repository and the binaries are built from this folder. Built: `distill-wa` (WhatsApp, whatsmeow). Planned: a Signal helper
(signalmeow, working name `distill-sm`; only its build probe exists so far, in `sm/`). Each one stays inert until the user links an account; it then acts as an extra device of that account and delivers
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
  (`json.Unmarshal(b, cli)`); `core/logsink` is excused, it encodes only its own log lines.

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
report, app-data requests, the group query below), nor code reached through cgo, which the helper does not use. The Signal
helper is type-checked on each build runner for that runner's platform only. The supervised run covers the library's own sends.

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

- Windows: put the binary into a folder that only administrators can write (for example `C:\Program Files\Klacks Distill Helpers\`);
  Distill refuses a binary in a folder the current user owns. After every update the new SHA-256 goes into Distill's
  configuration and Distill is restarted; the old hash refuses the new binary.
- Linux: the binary is owned by root and not writable by others.
- Turn on full-disk encryption (BitLocker, LUKS): the store is encrypted, memory and the page file are not.
- The binary is unsigned. Antivirus products and Smart App Control may flag or block Go binaries; if the helper list shows it as
  silent (`NoHello`), check that first and never work around it.
- Before the binary is given to anybody else, the provenance of the generated protobuf code (design L12) and the AGPL-3.0
  obligations (corresponding source, pinned library commits, build scripts) must be settled: while the binaries stay on your own
  machines nothing is distributed. This includes a third-party notices file (the licence text of every module linked into the
  binary, from `go version -m`), which does not exist yet and must be produced and shipped next to every binary before any
  distribution.
