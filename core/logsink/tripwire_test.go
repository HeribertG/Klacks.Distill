// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package logsink

import (
	"bytes"
	"fmt"
	"strings"
	"testing"
	"time"

	waBinary "go.mau.fi/whatsmeow/binary"
	"go.mau.fi/whatsmeow/types"
)

var (
	ownPhone = types.NewJID("490000000001", types.DefaultUserServer)
	other    = types.NewJID("490000000002", types.DefaultUserServer)
)

func node(tag string, attrs waBinary.Attrs, children ...waBinary.Node) waBinary.Node {
	n := waBinary.Node{Tag: tag, Attrs: attrs}
	if len(children) > 0 {
		n.Content = children
	}
	return n
}

func TestForbiddenOutgoing(t *testing.T) {
	cases := []struct {
		name string
		node waBinary.Node
		want bool
	}{
		{"presence", node("presence", waBinary.Attrs{"type": "available"}), true},
		{"presence subscription", node("presence", waBinary.Attrs{"to": other, "type": "subscribe"}), true},
		{"chat state", node("chatstate", waBinary.Attrs{"to": other}, node("composing", nil)), true},
		{"read receipt", node("receipt", waBinary.Attrs{"id": "A1", "to": other, "type": "read"}), true},
		{"read receipt for the own devices", node("receipt", waBinary.Attrs{"id": "A1", "to": other, "type": "read-self"}), true},
		{"played receipt", node("receipt", waBinary.Attrs{"id": "A1", "to": other, "type": "played"}), true},
		{"played receipt for the own devices", node("receipt", waBinary.Attrs{"id": "A1", "to": other, "type": "played-self"}), true},
		{"message to somebody", node("message", waBinary.Attrs{"id": "A1", "to": other, "type": "text"}), true},
		{"message without any category", node("message", waBinary.Attrs{"id": "A1", "to": ownPhone}), true},
		{"message with another category", node("message", waBinary.Attrs{"category": "status", "to": ownPhone}), true},
		{"delivery receipt", node("receipt", waBinary.Attrs{"id": "A1", "to": other}), false},
		{"inactive receipt", node("receipt", waBinary.Attrs{"id": "A1", "to": other, "type": "inactive"}), false},
		{"retry receipt", node("receipt", waBinary.Attrs{"id": "A1", "to": other, "type": "retry"}), false},
		{"history sync receipt", node("receipt", waBinary.Attrs{"id": "A1", "to": ownPhone, "type": "hist_sync"}), false},
		{"peer message receipt", node("receipt", waBinary.Attrs{"id": "A1", "to": ownPhone, "type": "peer_msg"}), false},
		{"peer message to the own phone", node("message", waBinary.Attrs{"category": "peer", "id": "A1", "to": ownPhone, "type": "text"}), false},
		{"info query", node("iq", waBinary.Attrs{"id": "A1", "type": "get", "xmlns": "w:g2"}), false},
		{"active signal", node("iq", waBinary.Attrs{"type": "set", "xmlns": "passive"}, node("active", nil)), false},
		{"acknowledgement", node("ack", waBinary.Attrs{"class": "message", "id": "A1"}), false},
		{"a presence only as a child", node("iq", waBinary.Attrs{"type": "set"}, node("presence", nil)), false},
		{"a tag that only starts like one", node("presenceless", nil), false},
		{"an attribute that only ends like the type", node("receipt", waBinary.Attrs{"subtype": "read"}), false},
	}
	for _, tc := range cases {
		t.Run(tc.name, func(t *testing.T) {
			n := tc.node
			if got := ForbiddenOutgoing(fmt.Sprint(&n)); got != tc.want {
				t.Fatalf("%s: got %v, want %v", &n, got, tc.want)
			}
		})
	}
}

func TestTheLibraryLogsAnOutgoingNodeWithPercentSAndAPointer(t *testing.T) {
	var out bytes.Buffer
	s := New(&out, time.Now)
	tripped := 0
	s.SetTripwire(func() { tripped++ })
	n := node("presence", waBinary.Attrs{"type": "available"})
	s.WhatsAppLogger().Sub("Send").Debugf("%s", &n)
	if tripped != 1 {
		t.Fatalf("tripped %d times", tripped)
	}
}

func TestTheTripwireEndsTheHelperOnAForbiddenNodeAndWritesOnlyACode(t *testing.T) {
	var out bytes.Buffer
	s := New(&out, time.Now)
	tripped := 0
	logger := s.WhatsAppLogger().Sub("Send")
	s.SetTripwire(func() { tripped++ })
	n := node("receipt", waBinary.Attrs{"id": "SECRETMESSAGEID", "to": other, "type": "read"})
	logger.Debugf("%s", &n)
	if tripped != 1 {
		t.Fatalf("tripped %d times", tripped)
	}
	if got := out.String(); got != "{\"level\":\"error\",\"code\":\"protocolError\"}\n" {
		t.Fatalf("stderr %q", got)
	}
	if strings.Contains(out.String(), "SECRETMESSAGEID") || strings.Contains(out.String(), "490000000002") {
		t.Fatal("the node text reached stderr")
	}
}

func TestTheTripwireLetsTheLibrarysOwnHousekeepingPass(t *testing.T) {
	var out bytes.Buffer
	s := New(&out, time.Now)
	tripped := 0
	s.SetTripwire(func() { tripped++ })
	logger := s.WhatsAppLogger().Sub("Send")
	for _, n := range []waBinary.Node{
		node("receipt", waBinary.Attrs{"id": "A1", "to": other, "type": "inactive"}),
		node("receipt", waBinary.Attrs{"id": "A1", "to": other, "type": "retry"}),
		node("message", waBinary.Attrs{"category": "peer", "to": ownPhone}),
		node("iq", waBinary.Attrs{"type": "get"}),
	} {
		logger.Debugf("%s", &n)
	}
	if tripped != 0 || out.Len() != 0 {
		t.Fatalf("tripped %d, stderr %q", tripped, out.String())
	}
}

func TestOnlyTheSendLoggerWatchesAndWithoutATripwireNothingHappens(t *testing.T) {
	var out bytes.Buffer
	s := New(&out, time.Now)
	n := node("presence", waBinary.Attrs{"type": "available"})
	s.WhatsAppLogger().Sub("Send").Debugf("%s", &n)
	tripped := 0
	s.SetTripwire(func() { tripped++ })
	s.WhatsAppLogger().Sub("Recv").Debugf("%s", &n)
	s.WhatsAppLogger().Debugf("%s", &n)
	s.WhatsAppLogger().Sub("Send").Sub("Deeper").Debugf("%s", &n)
	s.WhatsAppLogger().Sub("Send").Debugf("not a node")
	s.WhatsAppLogger().Sub("Send").Debugf("%s %s", &n, &n)
	if tripped != 0 || out.Len() != 0 {
		t.Fatalf("tripped %d, stderr %q", tripped, out.String())
	}
}
