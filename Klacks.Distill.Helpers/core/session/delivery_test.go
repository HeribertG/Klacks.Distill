// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package session_test

import (
	"context"
	"testing"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session/sessiontest"
)

var owner = &contract.Self{Key: "2X6XV2P3CR47AGJDN44N6BEHER", Name: "Owner", PhoneLast2: "42"}

func anna(preview string) contract.Message {
	return contract.Message{
		ExternalID: "O7TBTSPXUPELZV7TGQG6QVAQKE:3EB0A1B2C3D4E5F60001",
		Chat:       contract.Chat{Key: "O7TBTSPXUPELZV7TGQG6QVAQKE", Kind: contract.ChatDirect, Label: "Anna"},
		Sender:     contract.Sender{Key: "O7TBTSPXUPELZV7TGQG6QVAQKE", Name: "Anna", NameSource: contract.NameContact},
		Context:    contract.ContextDirect, SentUTC: "2026-11-28T08:05:00Z", ServerUTC: "2026-11-28T08:05:01Z",
		ContentKind: contract.KindText, PreviewSource: preview,
	}
}

func started(t *testing.T, fake *sessiontest.Fake) *sessiontest.Harness {
	t.Helper()
	fake.Self = owner
	h := sessiontest.Start(t, fake, hello)
	h.Next()
	h.Send(startLine)
	h.Next()
	return h
}

func TestDeliverWaitsForTheAck(t *testing.T) {
	results := make(chan bool, 1)
	fake := &sessiontest.Fake{}
	h := started(t, fake)
	go func() { results <- fake.Events.Deliver(context.Background(), anna("Hallo")) }()
	msg := h.Next()
	if msg["t"] != "message" || msg["seq"] != float64(1) {
		t.Fatalf("got %v", msg)
	}
	select {
	case <-results:
		t.Fatal("Deliver returned before the ack")
	default:
	}
	h.Send(`{"t":"ack","seq":1}`)
	if !<-results {
		t.Fatal("ack must return true")
	}
}

func TestNackReturnsFalse(t *testing.T) {
	results := make(chan bool, 1)
	fake := &sessiontest.Fake{}
	h := started(t, fake)
	go func() { results <- fake.Events.Deliver(context.Background(), anna("Hallo")) }()
	h.Next()
	h.Send(`{"t":"nack","seq":1,"reason":"storage"}`)
	if <-results {
		t.Fatal("nack must return false")
	}
}

func TestTheAckDeadlineFailsTheHandlerAndALateAckIsIgnored(t *testing.T) {
	results := make(chan bool, 2)
	fake := &sessiontest.Fake{Self: owner}
	h := sessiontest.Start(t, fake, hello, session.AckDeadline)
	h.Next()
	h.Send(startLine)
	h.Next()
	go func() { results <- fake.Events.Deliver(context.Background(), anna("Hallo")) }()
	h.Next()
	if <-results {
		t.Fatal("the deadline must return false")
	}
	h.Send(`{"t":"ack","seq":1}`)
	go func() { results <- fake.Events.Deliver(context.Background(), anna("Zweite")) }()
	if got := h.Next(); got["seq"] != float64(2) {
		t.Fatalf("the late ack must not resolve the next message: %v", got)
	}
}

func TestOnlyOneMessageInFlight(t *testing.T) {
	fake := &sessiontest.Fake{}
	h := started(t, fake)
	results := make(chan bool, 2)
	go func() { results <- fake.Events.Deliver(context.Background(), anna("eins")) }()
	first := h.Next()
	go func() { results <- fake.Events.Deliver(context.Background(), anna("zwei")) }()
	h.Send(`{"t":"status"}`)
	if got := h.Next(); got["t"] != "state" {
		t.Fatalf("a second message crossed before the ack: %v", got)
	}
	h.Send(`{"t":"ack","seq":1}`)
	<-results
	if got := h.Next(); got["seq"] != float64(2) || first["seq"] != float64(1) {
		t.Fatalf("got %v", got)
	}
}

func TestShutdownWhileAMessageWaitsFailsIt(t *testing.T) {
	fake := &sessiontest.Fake{}
	h := started(t, fake)
	results := make(chan bool, 1)
	go func() { results <- fake.Events.Deliver(context.Background(), anna("Hallo")) }()
	h.Next()
	h.Send(`{"t":"shutdown"}`)
	if got := h.Next(); got["t"] != "bye" {
		t.Fatalf("got %v", got)
	}
	if <-results {
		t.Fatal("the waiting message must not be acknowledged")
	}
}

func TestUnlinkWhileAMessageWaits(t *testing.T) {
	fake := &sessiontest.Fake{OnUnlink: func(*sessiontest.Fake) bool { return true }}
	h := started(t, fake)
	results := make(chan bool, 1)
	go func() { results <- fake.Events.Deliver(context.Background(), anna("Hallo")) }()
	h.Next()
	h.Send(`{"t":"unlink"}`)
	if got := h.Next(); got["t"] != "unlinked" || got["confirmed"] != true {
		t.Fatalf("got %v", got)
	}
	if got := h.Next(); got["t"] != "bye" {
		t.Fatalf("got %v", got)
	}
	if <-results {
		t.Fatal("not acknowledged")
	}
}

func TestPreviewIsStrippedWhenOffOrForProtectedMessages(t *testing.T) {
	cases := map[string]func(*contract.Message){
		"disappearing": func(m *contract.Message) { m.Flags.Disappearing = true },
		"view once":    func(m *contract.Message) { m.Flags.ViewOnce = true },
		"restricted":   func(m *contract.Message) { m.Flags.Restricted = true },
	}
	for name, mutate := range cases {
		t.Run(name, func(t *testing.T) {
			fake := &sessiontest.Fake{}
			h := started(t, fake)
			m := anna("This text must never be stored")
			mutate(&m)
			go fake.Events.Deliver(context.Background(), m)
			got := h.Next()
			if got["t"] != "message" || got["previewSource"] != nil {
				t.Fatalf("preview crossed: %v", got)
			}
		})
	}
	t.Run("switch off", func(t *testing.T) {
		fake := &sessiontest.Fake{}
		h := started(t, fake)
		h.Send(`{"t":"configure","previewEnabled":false}`)
		h.Send(`{"t":"status"}`)
		h.Next()
		go fake.Events.Deliver(context.Background(), anna("Hallo"))
		got := h.Next()
		if got["t"] != "message" || got["previewSource"] != nil {
			t.Fatalf("preview crossed: %v", got)
		}
	})
	t.Run("switched on keeps it", func(t *testing.T) {
		fake := &sessiontest.Fake{}
		h := started(t, fake)
		go fake.Events.Deliver(context.Background(), anna("Hallo"))
		if got := h.Next(); got["previewSource"] != "Hallo" {
			t.Fatalf("the preview must cross when allowed: %v", got)
		}
	})
}

func TestAnInvalidMessageIsDroppedAndAcknowledgedToTheLibrary(t *testing.T) {
	fake := &sessiontest.Fake{}
	h := started(t, fake)
	bad := anna("x")
	bad.ExternalID = "not-a-valid-id@s.whatsapp.net:3EB0A1"
	if !fake.Events.Deliver(context.Background(), bad) {
		t.Fatal("an invalid message returns true so the network does not redeliver it forever (P9)")
	}
	fromMe := anna("x")
	fromMe.Flags.FromMe = true
	if !fake.Events.Deliver(context.Background(), fromMe) {
		t.Fatal("fromMe is dropped the same way")
	}
	h.Send(`{"t":"status"}`)
	if got := h.Next(); got["t"] != "state" {
		t.Fatalf("nothing may have crossed: %v", got)
	}
}
