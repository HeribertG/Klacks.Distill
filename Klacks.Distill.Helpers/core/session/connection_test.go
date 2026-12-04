// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package session_test

import (
	"context"
	"testing"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session/sessiontest"
)

const orderingWait = 150 * time.Millisecond

func startedFiring(t *testing.T, fake *sessiontest.Fake, fire ...time.Duration) *sessiontest.Harness {
	t.Helper()
	fake.Self = owner
	h := sessiontest.Start(t, fake, hello, fire...)
	h.Next()
	h.Send(startLine)
	h.Next()
	return h
}

func TestDrainCountsAndEndsAfterQuiet(t *testing.T) {
	fake := &sessiontest.Fake{OnConnect: func(f *sessiontest.Fake) {
		f.Events.State(contract.StateConnected)
		f.Events.Deliver(context.Background(), anna("eins"))
		f.Events.QueueComplete()
	}}
	h := startedFiring(t, fake, session.DrainQuiet)
	h.Send(`{"t":"connect","mode":"drain","maxSeconds":90}`)
	if got := h.Next(); got["state"] != "connected" || got["self"] != nil {
		t.Fatalf("got %v", got)
	}
	h.Next()
	h.Send(`{"t":"ack","seq":1}`)
	if got := h.Next(); got["t"] != "drained" || got["count"] != float64(1) || got["completed"] != true {
		t.Fatalf("got %v", got)
	}
	if got := h.Next(); got["state"] != "idle" {
		t.Fatalf("got %v", got)
	}
}

func TestDrainTimeoutIsNotCompleted(t *testing.T) {
	fake := &sessiontest.Fake{Self: owner, OnConnect: func(f *sessiontest.Fake) { f.Events.State(contract.StateConnected) }}
	h := sessiontest.StartManual(t, fake, hello, 90*time.Second)
	h.Next()
	h.Send(startLine)
	h.Next()
	h.Send(`{"t":"connect","mode":"drain","maxSeconds":90}`)
	h.Next()
	h.Fire(90 * time.Second)
	if got := h.Next(); got["t"] != "drained" || got["completed"] != false {
		t.Fatalf("got %v", got)
	}
}

func TestUnlinkDuringADrainSendsNoDrained(t *testing.T) {
	fake := &sessiontest.Fake{
		OnConnect: func(f *sessiontest.Fake) { f.Events.State(contract.StateConnected) },
		OnUnlink:  func(*sessiontest.Fake) bool { return false },
	}
	h := startedFiring(t, fake)
	h.Send(`{"t":"connect","mode":"drain","maxSeconds":90}`)
	h.Next()
	h.Send(`{"t":"unlink"}`)
	if got := h.Next(); got["t"] != "unlinked" || got["confirmed"] != false {
		t.Fatalf("got %v", got)
	}
	if got := h.Next(); got["t"] != "bye" {
		t.Fatalf("got %v", got)
	}
}

func TestTerminalStates(t *testing.T) {
	until := sessiontest.FixedNow.Add(24 * time.Hour)
	cases := []struct {
		name, state string
		lines       []string
	}{
		{"outdated", contract.StateOutdated, []string{"state", "drained"}},
		{"temp banned", contract.StateTempBanned, []string{"state", "drained"}},
		{"keys in use", contract.StateKeysInUse, []string{"state"}},
		{"logged out", contract.StateLoggedOut, []string{"state", "bye"}},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			fake := &sessiontest.Fake{OnConnect: func(f *sessiontest.Fake) { f.Events.Terminal(c.state, until) }}
			h := startedFiring(t, fake)
			h.Send(`{"t":"connect","mode":"drain","maxSeconds":90}`)
			for _, want := range c.lines {
				got := h.Next()
				if got["t"] != want {
					t.Fatalf("want %s, got %v", want, got)
				}
				if want == "state" && c.state == contract.StateTempBanned && got["until"] != "2026-11-29T08:00:00Z" {
					t.Fatalf("until: %v", got)
				}
				if want == "drained" && got["completed"] != false {
					t.Fatalf("got %v", got)
				}
			}
			if c.state == contract.StateLoggedOut {
				if code := h.Exit(); code != 0 {
					t.Fatalf("exit %d", code)
				}
				return
			}
			h.Send(`{"t":"status"}`)
			if got := h.Next(); got["state"] != c.state {
				t.Fatalf("the terminal state must stay: %v", got)
			}
		})
	}
}

func TestHeartbeatCarriesTrafficTime(t *testing.T) {
	traffic := time.Date(2026, 11, 28, 8, 0, 30, 0, time.UTC)
	fake := &sessiontest.Fake{OnConnect: func(f *sessiontest.Fake) {
		f.Events.Traffic(traffic)
		f.Events.State(contract.StateConnected)
	}}
	h := startedFiring(t, fake)
	h.Send(`{"t":"connect","mode":"stay"}`)
	h.Next()
	h.Ticks <- sessiontest.FixedNow
	if got := h.Next(); got["t"] != "heartbeat" || got["connected"] != true || got["lastServerTrafficUtc"] != "2026-11-28T08:00:30Z" {
		t.Fatalf("got %v", got)
	}
}

func TestPrimaryIdleIsWrittenAndAnsweredOnStatus(t *testing.T) {
	fake := &sessiontest.Fake{OnConnect: func(f *sessiontest.Fake) {
		f.Events.State(contract.StateConnected)
		f.Events.State(contract.StatePrimaryIdle)
	}}
	h := startedFiring(t, fake)
	h.Send(`{"t":"connect","mode":"stay"}`)
	h.Next()
	if got := h.Next(); got["state"] != "primaryIdle" {
		t.Fatalf("got %v", got)
	}
	h.Send(`{"t":"status"}`)
	if got := h.Next(); got["state"] != "primaryIdle" {
		t.Fatalf("got %v", got)
	}
}

func TestRevokedOnlyForAckedOrDirect(t *testing.T) {
	fake := &sessiontest.Fake{}
	h := startedFiring(t, fake)
	fake.Events.Revoked("4OIKWRQT5VUM4TUP62OFGBEEZO:3EB0A1B2C3D4E5F60099", false)
	fake.Events.Revoked("O7TBTSPXUPELZV7TGQG6QVAQKE:3EB0A1B2C3D4E5F60098", true)
	if got := h.Next(); got["t"] != "revoked" || got["externalId"] != "O7TBTSPXUPELZV7TGQG6QVAQKE:3EB0A1B2C3D4E5F60098" {
		t.Fatalf("the group revoke of an unknown message must not cross: %v", got)
	}
}

func TestDrainEndThenImmediateConnectKeepsTheOrder(t *testing.T) {
	fake := &sessiontest.Fake{OnConnect: func(f *sessiontest.Fake) {
		f.Events.State(contract.StateConnected)
		f.Events.QueueComplete()
	}}
	h := startedFiring(t, fake, session.DrainQuiet)
	h.Send(`{"t":"connect","mode":"drain","maxSeconds":90}`)
	h.Next()
	if got := h.Next(); got["t"] != "drained" {
		t.Fatalf("got %v", got)
	}
	h.Next()
	h.Send(`{"t":"connect","mode":"drain","maxSeconds":90}`)
	h.Next()
	h.Next()
	h.Next()
	h.Send(`{"t":"status"}`)
	h.Next()
	calls := fake.CallList()
	want := []string{"open", "connect", "disconnect", "connect"}
	if len(calls) < len(want) {
		t.Fatalf("calls %v", calls)
	}
	for i, c := range want {
		if calls[i] != c {
			t.Fatalf("order %v, want prefix %v", calls, want)
		}
	}
}

func TestAConnectWaitsForAPendingDisconnect(t *testing.T) {
	fake := &sessiontest.Fake{
		OnConnect: func(f *sessiontest.Fake) {
			f.Events.State(contract.StateConnected)
			f.Events.QueueComplete()
		},
		OnDisconnect: func(f *sessiontest.Fake) { <-f.Gate("disconnect") },
	}
	h := startedFiring(t, fake, session.DrainQuiet)
	h.Send(`{"t":"connect","mode":"drain","maxSeconds":90}`)
	for range 3 {
		h.Next()
	}
	h.Send(`{"t":"connect","mode":"drain","maxSeconds":90}`)
	time.Sleep(orderingWait)
	if calls := fake.CallList(); len(calls) != 2 {
		t.Fatalf("the second connect ran before the first disconnect finished: %v", calls)
	}
	fake.Release("disconnect")
	for range 3 {
		h.Next()
	}
	h.Send(`{"t":"status"}`)
	h.Next()
	want := []string{"open", "connect", "disconnect", "connect"}
	calls := fake.CallList()
	for i, c := range want {
		if i >= len(calls) || calls[i] != c {
			t.Fatalf("order %v, want prefix %v", calls, want)
		}
	}
}

func TestADrainWhileConnectedCompletesWithoutWaitingForTheQueue(t *testing.T) {
	fake := &sessiontest.Fake{OnConnect: func(f *sessiontest.Fake) {
		if len(f.CallList()) > 2 {
			return
		}
		f.Events.State(contract.StateConnected)
	}}
	h := startedFiring(t, fake, session.DrainQuiet)
	h.Send(`{"t":"connect","mode":"stay"}`)
	h.Next()
	h.Send(`{"t":"connect","mode":"drain","maxSeconds":90}`)
	if got := h.Next(); got["t"] != "drained" || got["completed"] != true {
		t.Fatalf("got %v", got)
	}
}
