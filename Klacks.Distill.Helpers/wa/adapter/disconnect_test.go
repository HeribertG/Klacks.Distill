// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"errors"
	"slices"
	"testing"

	"go.mau.fi/whatsmeow/types/events"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

func TestEveryPermanentDisconnectThatHasNoStateOfItsOwnMakesTheAccountUnreachable(t *testing.T) {
	cases := []struct {
		name  string
		event any
	}{
		{"an unknown connect failure", &events.ConnectFailure{Reason: events.ConnectFailureBadUserAgent}},
		{"a connect failure with a reason the library does not know", &events.ConnectFailure{Reason: 599}},
		{"a failed token refresh", &events.CATRefreshError{Error: errors.New("refresh")}},
	}
	for _, tc := range cases {
		t.Run(tc.name, func(t *testing.T) {
			rec := newRecorder()
			a := newTestAdapter(t, rec, &fakeDirectory{})
			a.handle(tc.event)
			if got := rec.list(); !slices.Equal(got, []string{"traffic", "state unreachable"}) {
				t.Fatalf("calls %v", got)
			}
		})
	}
}

func TestAPermanentDisconnectThatHasAStateOfItsOwnKeepsIt(t *testing.T) {
	rec := newRecorder()
	a := newTestAdapter(t, rec, &fakeDirectory{})
	a.handle(&events.ClientOutdated{})
	if got := rec.list(); !slices.Equal(got, []string{"traffic", "terminal outdated"}) {
		t.Fatalf("calls %v", got)
	}
}

func TestDuringALinkNeitherADisconnectNorAConnectFailureWritesAStateAndTheDropIsRemembered(t *testing.T) {
	for name, event := range map[string]any{"disconnected": &events.Disconnected{}, "connect failure": &events.ConnectFailure{Reason: events.ConnectFailureBadUserAgent}} {
		t.Run(name, func(t *testing.T) {
			rec := newRecorder()
			a := newTestAdapter(t, rec, &fakeDirectory{})
			a.linking = true
			a.handle(event)
			for _, c := range rec.list() {
				if c != "traffic" {
					t.Fatalf("the link reports its own end, a state line would overwrite it: %v", rec.list())
				}
			}
			if !a.linkDropped {
				t.Fatal("the drop must be remembered so that an expired channel is not reported as expired codes")
			}
		})
	}
}

func TestADisconnectOfADeviceThatIsNotLinkedWritesNoState(t *testing.T) {
	rec := newRecorder()
	a := newTestAdapter(t, rec, &fakeDirectory{})
	a.own = func() Self { return Self{} }
	a.handle(&events.Disconnected{})
	a.handle(&events.ConnectFailure{Reason: events.ConnectFailureBadUserAgent})
	if got := rec.list(); !slices.Equal(got, []string{"traffic"}) {
		t.Fatalf("a helper without a linked account has no idle or unreachable state: %v", got)
	}
}

func TestALinkMarksItselfWhileItRunsAndForgetsTheLastDropWhenItStarts(t *testing.T) {
	rec := newRecorder()
	a := newTestAdapter(t, rec, &fakeDirectory{})
	a.linkDropped = true
	seen := false
	a.runLink = func(context.Context, string, string) {
		a.mu.Lock()
		seen = a.linking && !a.linkDropped
		a.mu.Unlock()
	}
	a.Link(context.Background(), contract.LinkQR, "")
	if !seen {
		t.Fatal("while the link runs it is marked, and an old drop is forgotten")
	}
	if a.linking {
		t.Fatal("the mark must end with the link")
	}
}

func TestEveryEndOfALinkMapsToOneOfTheContractsReasons(t *testing.T) {
	cases := []struct {
		name    string
		step    qrStep
		ctxErr  error
		dropped bool
		want    string
	}{
		{"cancelled by Distill", qrRefused, context.Canceled, false, contract.LinkCancelled},
		{"cancelled wins over a late item", qrOutdated, context.Canceled, false, contract.LinkCancelled},
		{"the link window ran out", qrRefused, context.DeadlineExceeded, false, contract.LinkExpired},
		{"the codes ran out", qrExpired, nil, false, contract.LinkExpired},
		{"the socket dropped before the codes ran out", qrExpired, nil, true, contract.LinkNetworkRefused},
		{"the client is outdated", qrOutdated, nil, false, contract.LinkOutdated},
		{"an event the helper cannot answer", qrRefused, nil, false, contract.LinkNetworkRefused},
		{"the channel closed without a last item", qrRefused, nil, true, contract.LinkNetworkRefused},
	}
	for _, tc := range cases {
		t.Run(tc.name, func(t *testing.T) {
			if got := linkFailureReason(tc.step, tc.ctxErr, tc.dropped); got != tc.want {
				t.Fatalf("got %q, want %q", got, tc.want)
			}
		})
	}
}
