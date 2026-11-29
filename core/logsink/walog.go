// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package logsink

import (
	"fmt"
	"strings"

	waLog "go.mau.fi/whatsmeow/util/log"
)

const sendLogModule = "Send"

// waBridge turns whatsmeow's log calls into fixed codes; the message text and its arguments are dropped unread.
type waBridge struct{ s *Sink }

func (s *Sink) WhatsAppLogger() waLog.Logger { return waBridge{s: s} }

func (b waBridge) Warnf(string, ...any)  { b.s.WarnCode(CodeLibraryWarning) }
func (b waBridge) Errorf(string, ...any) { b.s.Error(CodeLibraryError) }
func (b waBridge) Infof(string, ...any)  {}
func (b waBridge) Debugf(string, ...any) {}

// Sub hands the library its sub-loggers; only "Send", where the library logs every outgoing node before it writes the frame,
// carries the tripwire.
func (b waBridge) Sub(module string) waLog.Logger {
	if module == sendLogModule {
		return sendTripwire{waBridge: b}
	}
	return b
}

type sendTripwire struct{ waBridge }

func (t sendTripwire) Sub(string) waLog.Logger { return t.waBridge }

// Debugf looks at the outgoing node in memory only. A forbidden node writes one fixed code and calls the tripwire, which ends
// the helper before the frame is written (the library's log call comes first). The node text is never kept or logged.
func (t sendTripwire) Debugf(_ string, args ...any) {
	trip := t.s.tripwire()
	if trip == nil || len(args) != 1 {
		return
	}
	if ForbiddenOutgoing(fmt.Sprint(args[0])) {
		t.s.Error(CodeProtocolError)
		trip()
	}
}

// SetTripwire installs the function called when the library is about to send a node the helper must never send.
func (s *Sink) SetTripwire(trip func()) {
	s.mu.Lock()
	s.trip = trip
	s.mu.Unlock()
}

func (s *Sink) tripwire() func() {
	s.mu.Lock()
	defer s.mu.Unlock()
	return s.trip
}

// ForbiddenOutgoing reads only the opening tag of an outgoing node as the library prints it: a presence, a chat state, a read
// or played receipt (also the "-self" kinds), and a message that is not a peer message to the own phone.
func ForbiddenOutgoing(node string) bool {
	head, _, _ := strings.Cut(node, ">")
	tag := strings.TrimPrefix(head, "<")
	if end := strings.IndexAny(tag, " /"); end >= 0 {
		tag = tag[:end]
	}
	switch tag {
	case "presence", "chatstate":
		return true
	case "receipt":
		kind := attribute(head, "type")
		return strings.HasPrefix(kind, "read") || strings.HasPrefix(kind, "played")
	case "message":
		return attribute(head, "category") != "peer"
	}
	return false
}

func attribute(head, name string) string {
	_, rest, found := strings.Cut(head, " "+name+`="`)
	if !found {
		return ""
	}
	value, _, _ := strings.Cut(rest, `"`)
	return value
}
