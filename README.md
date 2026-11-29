# Klacks Distill Helpers

Optional, listening-only helper programs for Klacks Distill: `distill-wa` (WhatsApp, whatsmeow) and `distill-signal`
(Signal, signalmeow). Each one links to one account as an extra device and delivers only messages addressed to the owner to
Distill over stdin/stdout (contract: `contract/helper-contract.md`). Licence: AGPL-3.0-only. Not affiliated with WhatsApp or Signal.

## The listening-only guard and its limits

`go test ./guard/` walks the typed syntax trees of the helper's own code (`core`, `wa`, `cmd`, once for windows/arm64 and once
for linux/amd64) and fails on every library function that is not on the allow-list (`guard/allowlist.go`), on link and unlink
functions outside `linkDevice` and `unlinkDevice`, on library fields and package variables that are assigned (or addressed, or set in a literal) with
anything but the allowed value, and on `reflect`, `unsafe`, `plugin`, `go:linkname`, dot imports of a library, file writers
(`os.Create`, `os.WriteFile`, `os.OpenFile`, `os.CreateTemp`, `os.MkdirTemp`) and process starts (`os/exec`, `os.StartProcess`).
A `replace` of a library module or a `vendor` folder fails another test.

The guard cannot see calls through an interface value or a function value that holds a library method (for example a method
stored in a struct field and called elsewhere), nor a library package variable that is copied into a local one and changed
through the copy; `TestKnownLimitInterfaceConversionIsNotCaught` pins the first limit. It cannot see
what the library does internally or by itself (receipts, retry requests, peer messages, the active signal, pre-key uploads, the
daily report, app-data requests), nor code reached through cgo, which the helper does not use. The supervised run covers the
library's own sends.

## What the WhatsApp helper tells you (statement S1)

"Distill links to your WhatsApp account as an extra device using an unofficial open-source program (whatsmeow). It never sends
messages, read receipts, reactions, typing or an online status, and your contacts see nothing of it. Like every linked device it
confirms to WhatsApp's servers that messages arrived (WhatsApp's apps do not show this confirmation to the sender), exchanges keys
with WhatsApp and with your phone, sends a small status report to WhatsApp once a day, and logs in briefly every 15 minutes.
WhatsApp can recognise that it is not one of its own apps and may restrict or ban your account; using an unofficial client is
against WhatsApp's terms whatever Distill does. While Distill is connected, your phone may not show notifications."

In detail, besides what Distill asks for, the WhatsApp library itself sends, as every linked device does: a delivery receipt for
each message it decrypted (sent as "inactive", which WhatsApp's apps do not show to the sender); a retry request when a message
cannot be decrypted; messages to your own phone only (peer messages) to request encryption keys for contacts and app data; a
receipt that the history-sync notice arrived (Distill never downloads history); an "active" signal once per connection and, when
the supply runs low, encryption pre-key uploads to WhatsApp's servers; a daily status report (unified session); and requests for
app-data updates. It never sends presence (online or typing), read receipts, reactions or messages to anyone else, by itself or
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

## Linking by phone number (code) instead of QR

QR is the default. With the 8-digit code WhatsApp validates the device name as "Browser (OS)", so the phone may list
"Chrome (Windows)" (or "Chrome (Linux)") under "Linked devices" instead of "Klacks Distill (read-only)". The code path stays
available as the second choice; the supervised run (R2) measures what the phone really shows.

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
  machines nothing is distributed.
