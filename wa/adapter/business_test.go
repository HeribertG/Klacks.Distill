// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"slices"
	"testing"

	"go.mau.fi/whatsmeow/types/events"
)

const businessPairing = "Muster AG"

func TestAFailedLogoutOfABusinessAccountDeletesTheDeviceBeforeTheLinkFails(t *testing.T) {
	rec := newRecorder()
	a, _ := businessAdapter(t, rec, false)
	a.handle(&events.PairSuccess{ID: ownerPN, LID: ownerLID, BusinessName: businessPairing})
	a.handle(&events.Connected{})
	waitFor(t, func() bool { return slices.Contains(rec.list(), "linkFailed businessAccount") })
	want := []string{"traffic", "traffic", "unlink", "forget", "linkFailed businessAccount"}
	if got := rec.list(); !slices.Equal(got, want) {
		t.Fatalf("calls %v, want %v", got, want)
	}
}

func TestALogoutThatWorkedNeedsNoLocalDelete(t *testing.T) {
	rec := newRecorder()
	a, _ := businessAdapter(t, rec, true)
	a.handle(&events.PairSuccess{ID: ownerPN, LID: ownerLID, BusinessName: businessPairing})
	a.handle(&events.Connected{})
	waitFor(t, func() bool { return slices.Contains(rec.list(), "linkFailed businessAccount") })
	if slices.Contains(rec.list(), "forget") {
		t.Fatalf("the library deleted the device itself: %v", rec.list())
	}
}

func TestAMessageIsStillRefusedAfterTheBusinessAccountWasRemoved(t *testing.T) {
	rec := newRecorder()
	a, _ := businessAdapter(t, rec, false)
	a.handle(&events.PairSuccess{ID: ownerPN, LID: ownerLID, BusinessName: businessPairing})
	a.handle(&events.Connected{})
	waitFor(t, func() bool { return slices.Contains(rec.list(), "linkFailed businessAccount") })
	if a.handle(directText("3EB0F1", "x")) {
		t.Fatal("the account is not a linked device: a message must not be acknowledged, and nothing may be delivered")
	}
	for _, c := range rec.list() {
		if len(c) >= 7 && c[:7] == "deliver" {
			t.Fatalf("delivered after the removal: %v", rec.list())
		}
	}
}

func TestClosingTheAdapterWhileABusinessAccountWaitsDeletesTheDevice(t *testing.T) {
	rec := newRecorder()
	a, _ := businessAdapter(t, rec, true)
	a.handle(&events.PairSuccess{ID: ownerPN, LID: ownerLID, BusinessName: businessPairing})
	a.Close()
	if !slices.Contains(rec.list(), "forget") {
		t.Fatalf("a business device must not stay in the store when the helper ends first: %v", rec.list())
	}
}

func TestClosingTheAdapterOfAnOrdinaryAccountDeletesNothing(t *testing.T) {
	rec := newRecorder()
	a, _ := businessAdapter(t, rec, true)
	a.handle(&events.PairSuccess{ID: ownerPN, LID: ownerLID})
	a.Close()
	if slices.Contains(rec.list(), "forget") {
		t.Fatalf("a linked ordinary account must keep its device: %v", rec.list())
	}
}
