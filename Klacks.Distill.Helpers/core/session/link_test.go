// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package session_test

import (
	"slices"
	"testing"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session/sessiontest"
)

const (
	qrLink = `{"t":"link","method":"qr"}`
)

func unlinked(t *testing.T, fake *sessiontest.Fake) *sessiontest.Harness {
	t.Helper()
	h := sessiontest.Start(t, fake, hello)
	h.Next()
	h.Send(startLine)
	if got := h.Next(); got["state"] != "notLinked" {
		t.Fatalf("got %v", got)
	}
	return h
}

func TestACancelLinkRightBehindTheLinkAlwaysEndsIt(t *testing.T) {
	fake := &sessiontest.Fake{OnCancel: func(f *sessiontest.Fake) { f.Events.LinkFailed(contract.LinkCancelled) }}
	h := unlinked(t, fake)
	h.Send(qrLink)
	h.Send(`{"t":"cancelLink"}`)
	if got := h.Next(); got["t"] != "linkFailed" || got["reason"] != "cancelled" {
		t.Fatalf("got %v", got)
	}
}

func TestASecondLinkWhileOneIsPendingIsRefused(t *testing.T) {
	fake := &sessiontest.Fake{OnCancel: func(f *sessiontest.Fake) { f.Events.LinkFailed(contract.LinkCancelled) }}
	h := unlinked(t, fake)
	h.Send(qrLink)
	h.Send(qrLink)
	if got := h.Next(); got["t"] != "error" || got["code"] != "badCommand" {
		t.Fatalf("got %v", got)
	}
	h.Send(`{"t":"cancelLink"}`)
	if got := h.Next(); got["reason"] != "cancelled" {
		t.Fatalf("got %v", got)
	}
	if links := countOf(fake.CallList(), "link"); links != 1 {
		t.Fatalf("the adapter was asked to link %d times: %v", links, fake.CallList())
	}
}

func TestALinkMayBeStartedAgainAfterItFailed(t *testing.T) {
	fake := &sessiontest.Fake{OnLink: func(f *sessiontest.Fake, _, _ string) { f.Events.LinkFailed(contract.LinkExpired) }}
	h := unlinked(t, fake)
	for range 2 {
		h.Send(qrLink)
		if got := h.Next(); got["t"] != "linkFailed" || got["reason"] != "expired" {
			t.Fatalf("got %v", got)
		}
		h.Send(`{"t":"status"}`)
		if got := h.Next(); got["state"] != "notLinked" {
			t.Fatalf("got %v", got)
		}
	}
}

func TestABusinessAccountEndsTheHelperBecauseItsDeviceIsGone(t *testing.T) {
	fake := &sessiontest.Fake{OnLink: func(f *sessiontest.Fake, _, _ string) { f.Events.LinkFailed(contract.LinkBusinessAccount) }}
	h := unlinked(t, fake)
	h.Send(qrLink)
	if got := h.Next(); got["t"] != "linkFailed" || got["reason"] != "businessAccount" {
		t.Fatalf("got %v", got)
	}
	if got := h.Next(); got["t"] != "bye" {
		t.Fatalf("the device was removed from the store, so the helper ends and Distill starts it again: %v", got)
	}
	if code := h.Exit(); code != 0 {
		t.Fatalf("exit %d", code)
	}
	if calls := fake.CallList(); !slices.Contains(calls, "close") {
		t.Fatalf("the adapter must be closed: %v", calls)
	}
}

func countOf(list []string, item string) int {
	n := 0
	for _, entry := range list {
		if entry == item {
			n++
		}
	}
	return n
}
