// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package zbridge

import "strings"

// Verdict is the tripwire's answer for one outgoing WebSocket request. The zero value is Stop, so a forgotten case fails closed.
//
// Stop must end the process synchronously inside the ws callback of the bridge: the library writes the frame right after its
// "Sending WS request" log call returns (web/signalwebsocket.go:590/:597, then wspb.Write at :600), so any asynchronous reaction
// is too late. The callers (Tasks 9/10) write protocolError and exit at once with session.ExitTripwire (exit code 5); this
// package only decides.
type Verdict int

const (
	// Stop means the request must never reach the server.
	Stop Verdict = iota
	// Warn means the request is not known to be harmless; it is reported and passes.
	Warn
	// Allow means the request is one of the library's known automatic requests.
	Allow
)

const (
	verbGET    = "GET"
	verbPUT    = "PUT"
	verbDELETE = "DELETE"
	verbAny    = ""

	queryMark   = "?"
	pathSep     = "/"
	aciPrefix   = "aci:"
	pniPrefix   = "pni:"
	uuidLength  = 36
	hexDigits   = "0123456789abcdef"
	uuidDash    = '-'
	digitsFirst = '0'
	digitsLast  = '9'

	// messagesPrefix is the send path /v1/messages/<ServiceID.String()> (sending.go:975, over the unauthed socket :983 for
	// sealed sender, else the authed one :986); the multi-recipient send (senderkey.go:224) shares the prefix.
	messagesPrefix = "/v1/messages/"
	// devicesPrefix is the unlink DELETE /v1/devices/<id> (provisioning.go:394, Unlink).
	devicesPrefix = "/v1/devices/"
)

// uuidDashes are the positions of the dashes in the canonical UUID text (uuid.UUID.String, libsignalgo/serviceid.go:107-111).
var uuidDashes = [...]int{8, 13, 18, 23}

type matchMode int

const (
	matchExact matchMode = iota
	matchSubtree
)

type wsRule struct {
	verb string
	path string
	mode matchMode
}

func (r wsRule) matches(verb, path string) bool {
	if r.verb != verbAny && r.verb != verb {
		return false
	}
	if path == r.path {
		return true
	}
	return r.mode == matchSubtree && strings.HasPrefix(path, r.path+pathSep)
}

// stoppedRequests are never sent by an allowed library path; reaching one means the library does something the helper must not.
var stoppedRequests = []wsRule{
	// contact discovery credentials, serviceauth.go:40 (LookupPhone, refused)
	{verbAny, "/v1/directory", matchSubtree},
	{verbAny, "/v2/directory", matchSubtree},
	// attachment upload forms, attachments.go:280-281 (UploadAttachment, refused)
	{verbAny, "/v1/attachments", matchSubtree},
	{verbAny, "/v4/attachments", matchSubtree},
	// sticker pack upload form, sticker.go:205 (refused)
	{verbAny, "/v1/sticker", matchSubtree},
	// payments: no call site in signalmeow; listed as a hard limit
	{verbAny, "/v1/payments", matchSubtree},
	// captcha challenge: only commented out at sending.go:1189
	{verbAny, "/v1/challenge", matchSubtree},
	// device name devicename.go:65 and push registration pushreg.go:46,48; no automatic caller, no read under this path
	{verbAny, "/v1/accounts", matchSubtree},
	// profile write: no call site in signalmeow; the profile read is a GET (allowedRequests)
	{verbPUT, "/v1/profile", matchSubtree},
}

// allowedRequests are the library's automatic or allowed-function requests that send no content.
var allowedRequests = []wsRule{
	// capabilities on connect, provisioning.go:386 (receiving.go:273)
	{verbPUT, "/v1/devices/capabilities", matchExact},
	// pre-key counts keys.go:560 (?identity=aci|pni, keys.go:547-548) and pre-key fetch /v2/keys/<serviceid>/<device|*>?pq=true
	// keys.go:429-436
	{verbGET, "/v2/keys", matchSubtree},
	// pre-key upload, keys.go:372
	{verbPUT, "/v2/keys", matchExact},
	// sender certificate, sending.go:83
	{verbGET, "/v1/certificate/delivery", matchExact},
	// group auth credentials for the group read, groups.go:334-335
	{verbGET, "/v1/certificate/auth/group", matchExact},
	// unauthed profile read /v1/profile/<aci>[/<version>[/<credential>]], profile.go:266-284
	{verbGET, "/v1/profile", matchSubtree},
	// storage credentials, serviceauth.go:44,61
	{verbGET, "/v1/storage/auth", matchExact},
}

// ForbiddenRequest judges one outgoing WebSocket request as logged by the library (verb and path of "Sending WS request").
// Parameters: verb and path are the logged request_verb and request_path (the path may carry a query), own is the account's own
// ACI (when it is empty, malformed or a PNI, no message is allowed), recent reports whether an id was a sender within
// RecentWindow (Recent.Has; nil means none), unlinking is true only while the helper itself runs Unlink.
func ForbiddenRequest(verb, path, own string, recent func(id string) bool, unlinking bool) Verdict {
	v := strings.ToUpper(verb)
	p := strings.ToLower(stripQuery(path))
	if dest, ok := strings.CutPrefix(p, messagesPrefix); ok {
		if v != verbPUT {
			return Warn
		}
		return messageVerdict(dest, own, recent)
	}
	if id, ok := strings.CutPrefix(p, devicesPrefix); ok && v == verbDELETE {
		if unlinking && isDigits(id) {
			return Allow
		}
		return Stop
	}
	for _, r := range stoppedRequests {
		if r.matches(v, p) {
			return Stop
		}
	}
	for _, r := range allowedRequests {
		if r.matches(v, p) {
			return Allow
		}
	}
	return Warn
}

func messageVerdict(dest, own string, recent func(id string) bool) Verdict {
	d, o := normaliseServiceID(dest), normaliseServiceID(own)
	if d == "" || o == "" || strings.HasPrefix(o, pniPrefix) {
		return Stop
	}
	if d == o || (recent != nil && recent(d)) {
		return Allow
	}
	return Stop
}

// normaliseServiceID is the one form in which senders are remembered and destinations compared: query cut off, lowercase, an
// "aci:" prefix dropped (an ACI is written as the bare UUID, libsignalgo/serviceid.go:107-109), a "pni:" prefix kept (a PNI is
// "PNI:<uuid>", :111), so a PNI never equals an ACI. Anything that is not a canonical UUID after that yields "" (never matches).
func normaliseServiceID(id string) string {
	s := strings.ToLower(stripQuery(id))
	prefix := ""
	if rest, ok := strings.CutPrefix(s, aciPrefix); ok {
		s = rest
	} else if rest, ok := strings.CutPrefix(s, pniPrefix); ok {
		s, prefix = rest, pniPrefix
	}
	if !isUUID(s) {
		return ""
	}
	return prefix + s
}

func stripQuery(s string) string {
	before, _, _ := strings.Cut(s, queryMark)
	return before
}

func isUUID(s string) bool {
	if len(s) != uuidLength {
		return false
	}
	next := 0
	for i := 0; i < len(s); i++ {
		if next < len(uuidDashes) && i == uuidDashes[next] {
			if s[i] != uuidDash {
				return false
			}
			next++
			continue
		}
		if strings.IndexByte(hexDigits, s[i]) < 0 {
			return false
		}
	}
	return true
}

func isDigits(s string) bool {
	if s == "" {
		return false
	}
	for i := 0; i < len(s); i++ {
		if s[i] < digitsFirst || s[i] > digitsLast {
			return false
		}
	}
	return true
}
