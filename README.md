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
