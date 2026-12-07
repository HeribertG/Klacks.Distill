// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package walog is the WhatsApp side of the helper's logging: the bridge that turns whatsmeow's log calls into the sink's fixed
// codes, the send tripwire on whatsmeow's "Send" logger and the silencing of libsignal's default logger. It lives outside the
// shared core so that a helper of another network does not link whatsmeow or go.mau.fi/libsignal through core/logsink.
// Parameters: s is the helper's sink; its tripwire (logsink.Sink.SetTripwire) is read at every outgoing node.
package walog

import (
	"fmt"
	"strings"

	waLog "go.mau.fi/whatsmeow/util/log"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

const sendLogModule = "Send"

// bridge turns whatsmeow's log calls into fixed codes; the message text and its arguments are dropped unread.
type bridge struct{ s *logsink.Sink }

// New returns the logger the helper hands to whatsmeow.
func New(s *logsink.Sink) waLog.Logger { return bridge{s: s} }

func (b bridge) Warnf(string, ...any)  { b.s.WarnCode(logsink.CodeLibraryWarning) }
func (b bridge) Errorf(string, ...any) { b.s.Error(logsink.CodeLibraryError) }
func (b bridge) Infof(string, ...any)  {}
func (b bridge) Debugf(string, ...any) {}

// Sub hands the library its sub-loggers; only "Send", where the library logs every outgoing node before it writes the frame,
// carries the tripwire.
func (b bridge) Sub(module string) waLog.Logger {
	if module == sendLogModule {
		return sendTripwire{bridge: b}
	}
	return b
}

type sendTripwire struct{ bridge }

func (t sendTripwire) Sub(string) waLog.Logger { return t.bridge }

// Debugf looks at the outgoing node in memory only. A forbidden node writes one fixed code and calls the tripwire, which ends
// the helper before the frame is written (the library's log call comes first). The node text is never kept or logged.
func (t sendTripwire) Debugf(_ string, args ...any) {
	trip := t.s.Tripwire()
	if trip == nil || len(args) != 1 {
		return
	}
	if ForbiddenOutgoing(fmt.Sprint(args[0])) {
		t.s.Error(logsink.CodeProtocolError)
		trip()
	}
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
