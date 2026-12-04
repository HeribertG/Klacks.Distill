// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"slices"
	"testing"
	"time"

	"go.mau.fi/whatsmeow"
	"go.mau.fi/whatsmeow/types/events"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

func TestTheQRChannelItemsAreSortedIntoTheContractsReasons(t *testing.T) {
	cases := []struct {
		name string
		item whatsmeow.QRChannelItem
		want qrStep
	}{
		{"a new code", whatsmeow.QRChannelItem{Event: whatsmeow.QRChannelEventCode, Code: "fake-qr-text", Timeout: 20 * time.Second}, qrCode},
		{"success", whatsmeow.QRChannelSuccess, qrSuccess},
		{"the codes ran out", whatsmeow.QRChannelTimeout, qrExpired},
		{"the client is outdated", whatsmeow.QRChannelClientOutdated, qrOutdated},
		{"an unexpected state", whatsmeow.QRChannelErrUnexpectedEvent, qrRefused},
		{"scanned without multidevice", whatsmeow.QRChannelScannedWithoutMultidevice, qrRefused},
		{"an error", whatsmeow.QRChannelItem{Event: whatsmeow.QRChannelEventError, Error: context.Canceled}, qrRefused},
		{"a passkey request is not supported by the helper (P13)", whatsmeow.QRChannelItem{Event: whatsmeow.QRChannelEventPasskeyRequest}, qrRefused},
		{"a passkey confirmation neither", whatsmeow.QRChannelItem{Event: whatsmeow.QRChannelEventPasskeyResponse}, qrRefused},
		{"something new", whatsmeow.QRChannelItem{Event: "new-in-a-later-version"}, qrRefused},
	}
	for _, tc := range cases {
		t.Run(tc.name, func(t *testing.T) {
			if got := classify(tc.item); got != tc.want {
				t.Fatalf("got %v, want %v", got, tc.want)
			}
		})
	}
}

func TestALinkWithoutAClientFailsAsRefusedAndNeverPanics(t *testing.T) {
	rec := newRecorder()
	a := newTestAdapter(t, rec, &fakeDirectory{})
	a.Link(context.Background(), contract.LinkQR, "")
	if got := rec.list(); !slices.Equal(got, []string{"linkFailed networkRefused"}) {
		t.Fatalf("calls %v", got)
	}
}

func TestPairingASuccessfulLinkReportsLinkedWithTheLastTwoDigits(t *testing.T) {
	rec := newRecorder()
	a := newTestAdapter(t, rec, &fakeDirectory{})
	a.handle(&events.PairSuccess{ID: ownerPN, LID: ownerLID})
	if got := rec.list(); !slices.Equal(got, []string{"traffic", "linked last2=42"}) {
		t.Fatalf("calls %v", got)
	}
}

func businessAdapter(t *testing.T, rec *recorder, logoutWorks bool) (*Adapter, chan time.Time) {
	t.Helper()
	a := newTestAdapter(t, rec, &fakeDirectory{contactName: annaName})
	fire := make(chan time.Time, 1)
	a.after = func(time.Duration) <-chan time.Time { return fire }
	a.unlink = func(ctx context.Context) bool {
		if _, ok := ctx.Deadline(); !ok {
			t.Error("the unlink must be bounded")
		}
		rec.record("unlink")
		return logoutWorks
	}
	a.forget = func(ctx context.Context) error {
		if ctx.Err() != nil {
			t.Error("the local delete must not depend on a context that may already be cancelled")
		}
		rec.record("forget")
		return nil
	}
	return a, fire
}

func TestABusinessAccountIsUnlinkedOnceItIsConnectedAgainAndNeverReportedLinked(t *testing.T) {
	rec := newRecorder()
	a, _ := businessAdapter(t, rec, true)
	a.handle(&events.PairSuccess{ID: ownerPN, LID: ownerLID, BusinessName: "Muster AG"})
	if a.handle(directText("3EB0E1", "x")) {
		t.Fatal("a message must not be acknowledged while the account is being removed")
	}
	a.handle(&events.Connected{})
	waitFor(t, func() bool { return slices.Contains(rec.list(), "linkFailed businessAccount") })
	want := []string{"traffic", "traffic", "traffic", "unlink", "linkFailed businessAccount"}
	if got := rec.list(); !slices.Equal(got, want) {
		t.Fatalf("calls %v, want %v", got, want)
	}
}

func TestABusinessAccountIsStillUnlinkedWhenTheReconnectNeverComes(t *testing.T) {
	rec := newRecorder()
	a, fire := businessAdapter(t, rec, true)
	a.handle(&events.PairSuccess{ID: ownerPN, LID: ownerLID, BusinessName: "Muster AG"})
	fire <- clockNow
	waitFor(t, func() bool { return slices.Contains(rec.list(), "linkFailed businessAccount") })
	a.handle(&events.Connected{})
	time.Sleep(50 * time.Millisecond)
	unlinks := 0
	for _, c := range rec.list() {
		if c == "unlink" {
			unlinks++
		}
	}
	if unlinks != 1 {
		t.Fatalf("the unlink ran %d times: %v", unlinks, rec.list())
	}
}
