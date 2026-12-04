// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package session_test

import (
	"testing"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session/sessiontest"
)

const startLine = `{"t":"start","contract":"1.0","storePath":"/x/store.db","storeKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","idKey":"AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=","deviceName":"Klacks Distill (read-only)","previewEnabled":true,"logLevel":"warning"}`

const tooLongOverflowBytes = 4096

var hello = contract.HelloLine("whatsapp", "0.1.0", "go.mau.fi/whatsmeow 3fe87b2", "2026-11-28T08:00:00Z")

func TestTheProbeGetsHelloAndByeWithoutAKey(t *testing.T) {
	fake := &sessiontest.Fake{}
	h := sessiontest.Start(t, fake, hello)
	if got := h.Next(); got["t"] != "hello" || got["network"] != "whatsapp" {
		t.Fatalf("got %v", got)
	}
	h.Send(`{"t":"shutdown"}`)
	if got := h.Next(); got["t"] != "bye" {
		t.Fatalf("got %v", got)
	}
	if code := h.Exit(); code != 0 {
		t.Fatalf("exit %d", code)
	}
	if calls := fake.CallList(); len(calls) != 0 {
		t.Fatalf("the adapter must not be touched before start: %v", calls)
	}
}

func TestStdinEOFBeforeStartExitsZero(t *testing.T) {
	h := sessiontest.Start(t, &sessiontest.Fake{}, hello)
	h.Next()
	_ = h.In.Close()
	if code := h.Exit(); code != 0 {
		t.Fatalf("exit %d", code)
	}
}

func TestCommandsBeforeStartAreNotStarted(t *testing.T) {
	h := sessiontest.Start(t, &sessiontest.Fake{}, hello)
	h.Next()
	for _, line := range []string{`{"t":"status"}`, `{"t":"connect","mode":"stay"}`, `{"t":"unlink"}`} {
		h.Send(line)
		if got := h.Next(); got["t"] != "error" || got["code"] != "notStarted" {
			t.Fatalf("%s: %v", line, got)
		}
	}
}

func TestUnknownAndBadCommands(t *testing.T) {
	h := sessiontest.Start(t, &sessiontest.Fake{Self: &contract.Self{Key: "2X6XV2P3CR47AGJDN44N6BEHER", PhoneLast2: "42"}}, hello)
	h.Next()
	h.Send(startLine)
	h.Next()
	h.Send(`{"t":"send","to":"x","text":"hi"}`)
	if got := h.Next(); got["code"] != "unknownCommand" {
		t.Fatalf("got %v", got)
	}
	h.Send(`{"t":"ack","seq":0}`)
	if got := h.Next(); got["code"] != "badCommand" {
		t.Fatalf("got %v", got)
	}
	h.Send(startLine)
	if got := h.Next(); got["code"] != "badCommand" {
		t.Fatalf("a second start: %v", got)
	}
}

func TestStartAnswersStateWithSelf(t *testing.T) {
	self := &contract.Self{Key: "2X6XV2P3CR47AGJDN44N6BEHER", Name: "Owner", PhoneLast2: "42"}
	h := sessiontest.Start(t, &sessiontest.Fake{Self: self}, hello)
	h.Next()
	h.Send(startLine)
	got := h.Next()
	if got["state"] != "idle" || got["self"].(map[string]any)["phoneLast2"] != "42" {
		t.Fatalf("got %v", got)
	}
	h.Send(`{"t":"status"}`)
	if got := h.Next(); got["state"] != "idle" || got["self"] == nil {
		t.Fatalf("status: %v", got)
	}
}

func TestStartOnAnEmptyStoreIsNotLinked(t *testing.T) {
	h := sessiontest.Start(t, &sessiontest.Fake{}, hello)
	h.Next()
	h.Send(startLine)
	if got := h.Next(); got["state"] != "notLinked" || got["self"] != nil {
		t.Fatalf("got %v", got)
	}
}

func TestStoreErrorsAreErrorLinesAndTheHelperStaysUnstarted(t *testing.T) {
	for err, code := range map[error]string{
		session.ErrStoreLocked: "storeLocked", session.ErrStoreUnreadable: "storeUnreadable", session.ErrStoreModeTooWide: "storeModeTooWide",
	} {
		h := sessiontest.Start(t, &sessiontest.Fake{OpenErr: err}, hello)
		h.Next()
		h.Send(startLine)
		if got := h.Next(); got["t"] != "error" || got["code"] != code {
			t.Fatalf("%v: %v", err, got)
		}
		h.Send(`{"t":"status"}`)
		if got := h.Next(); got["code"] != "notStarted" {
			t.Fatalf("after a failed start: %v", got)
		}
	}
}

func TestATooLongLineEndsTheHelper(t *testing.T) {
	h := sessiontest.Start(t, &sessiontest.Fake{}, hello)
	h.Next()
	go func() { _, _ = h.In.Write(make([]byte, contract.MaxLineBytes+tooLongOverflowBytes)) }()
	if code := h.Exit(); code != session.ExitProtocolFault {
		t.Fatalf("exit %d", code)
	}
}
