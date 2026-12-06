// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"errors"
	"fmt"
	"sync"
	"testing"
	"time"

	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web"
)

// connected starts the fake loops through Connect; the adapter must believe it has a client.
func connected(t *testing.T, ta *testAdapter) {
	t.Helper()
	ta.cli = &signalmeow.Client{}
	ta.Connect(context.Background())
	if starts, _ := ta.loops.counts(); starts != 1 {
		t.Fatalf("starts = %d after Connect, want 1", starts)
	}
}

func TestConnectionStatusesBecomeContractStates(t *testing.T) {
	outdatedErr := fmt.Errorf("unexpected status opening websocket: %w", web.HTTPStatusError{StatusCode: statusOutdated, Status: "499"})
	otherErr := fmt.Errorf("unexpected status opening websocket: %w", web.HTTPStatusError{StatusCode: 418, Status: "418"})
	tests := []struct {
		name    string
		idle    bool
		status  signalmeow.SignalConnectionStatus
		calls   string
		stopped bool
	}{
		{"connected", false, signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected}, "state connected", false},
		{"connected with an idle primary", true, signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected}, "state connected | state primaryIdle", false},
		{"disconnected", false, signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventDisconnected}, "state connecting", false},
		{"logged out", false, signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventLoggedOut}, "terminal loggedOut", false},
		{"499 is outdated and stops", false, signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventError, Err: outdatedErr}, "terminal outdated", true},
		{"another error retries", false, signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventError, Err: otherErr}, "state connecting", false},
		{"fatal error is unreachable and stops", false, signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventFatalError, Err: errors.New("x")}, "state unreachable", true},
		{"clean shutdown says nothing", false, signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionCleanShutdown}, "", false},
	}
	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			ta := newTestAdapter(t)
			ta.loops.idle = tt.idle
			connected(t, ta)
			ta.loops.send(tt.status)
			if tt.calls != "" {
				waitFor(t, tt.calls, func() bool { return joined(ta.rec.list()) == tt.calls })
			}
			if tt.stopped {
				waitFor(t, "the loops to stop", func() bool { _, stops := ta.loops.counts(); return stops == 1 })
			}
			time.Sleep(10 * time.Millisecond)
			if got := joined(ta.rec.list()); got != tt.calls {
				t.Fatalf("calls %q, want %q", got, tt.calls)
			}
			if _, stops := ta.loops.counts(); (stops == 1) != tt.stopped {
				t.Fatalf("stops = %d, stopped want %t", stops, tt.stopped)
			}
		})
	}
}

func TestOutdatedNeedsTheValueTypeOfTheStatusError(t *testing.T) {
	var pointer error = &web.HTTPStatusError{StatusCode: statusOutdated}
	if outdated(fmt.Errorf("x: %w", pointer)) {
		t.Fatal("the library wraps the value type; a pointer must not match")
	}
	if !outdated(fmt.Errorf("x: %w", web.HTTPStatusError{StatusCode: statusOutdated})) {
		t.Fatal("a wrapped 499 value is outdated")
	}
	if outdated(nil) {
		t.Fatal("nil is not outdated")
	}
}

func TestConnectTwiceStartsOnceAndDisconnectReportsIdle(t *testing.T) {
	ta := newTestAdapter(t)
	ta.Connect(context.Background())
	if starts, _ := ta.loops.counts(); starts != 0 {
		t.Fatal("an unlinked adapter started its loops")
	}
	connected(t, ta)
	ta.Connect(context.Background())
	if starts, _ := ta.loops.counts(); starts != 1 {
		t.Fatalf("starts = %d after a second Connect, want 1", starts)
	}
	ta.Disconnect()
	ta.Disconnect()
	if _, stops := ta.loops.counts(); stops != 1 {
		t.Fatalf("stops = %d, want 1", stops)
	}
	if got := joined(ta.rec.list()); got != "state idle" {
		t.Fatalf("calls %q, want one idle state", got)
	}
}

func TestAStatusOfAStoppedGenerationIsDropped(t *testing.T) {
	ta := newTestAdapter(t)
	connected(t, ta)
	ta.loops.mu.Lock()
	old := ta.loops.channels[0]
	ta.loops.mu.Unlock()
	ta.conn.Lock()
	ta.gen++
	ta.conn.Unlock()
	old <- signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected}
	time.Sleep(20 * time.Millisecond)
	if got := joined(ta.rec.list()); got != "" {
		t.Fatalf("a stale status was reported: %q", got)
	}
}

// fakeAfter hands out timers the test fires by hand.
type fakeAfter struct {
	mu     sync.Mutex
	timers []chan time.Time
	waits  []time.Duration
}

func (f *fakeAfter) after(d time.Duration) <-chan time.Time {
	f.mu.Lock()
	defer f.mu.Unlock()
	ch := make(chan time.Time, 1)
	f.timers = append(f.timers, ch)
	f.waits = append(f.waits, d)
	return ch
}

func (f *fakeAfter) fire(i int) {
	f.mu.Lock()
	ch := f.timers[i]
	f.mu.Unlock()
	ch <- time.Time{}
}

func (f *fakeAfter) count() int {
	f.mu.Lock()
	defer f.mu.Unlock()
	return len(f.timers)
}

func TestANackRestartsTheLoopsAtMostEveryFiveMinutes(t *testing.T) {
	ta := newTestAdapter(t)
	timers := &fakeAfter{}
	ta.after = timers.after
	ta.look.recipients[peerACI] = nil
	connected(t, ta)
	ta.rec.deliverResult = false

	if ta.handle(directText(peerACI)) {
		t.Fatal("a nacked message must not be acked")
	}
	waitFor(t, "the first restart", func() bool { starts, stops := ta.loops.counts(); return starts == 2 && stops == 1 })

	ta.clock.advance(time.Minute)
	ta.handle(directText(peerACI))
	ta.handle(directText(peerACI))
	waitFor(t, "one deferred restart", func() bool { return timers.count() == 1 })
	time.Sleep(20 * time.Millisecond)
	if starts, _ := ta.loops.counts(); starts != 2 {
		t.Fatalf("starts = %d inside the five minutes, want 2", starts)
	}
	timers.mu.Lock()
	wait := timers.waits[0]
	timers.mu.Unlock()
	if wait != redeliveryInterval-time.Minute {
		t.Fatalf("deferred restart after %v, want %v", wait, redeliveryInterval-time.Minute)
	}
	ta.clock.advance(wait)
	timers.fire(0)
	waitFor(t, "the deferred restart", func() bool { starts, stops := ta.loops.counts(); return starts == 3 && stops == 2 })
	if timers.count() != 1 {
		t.Fatalf("the third nack scheduled a second restart (%d timers)", timers.count())
	}
}

func TestANackWithoutRunningLoopsOrAfterCloseRestartsNothing(t *testing.T) {
	ta := newTestAdapter(t)
	ta.rec.deliverResult = false
	ta.handle(directText(peerACI))
	time.Sleep(20 * time.Millisecond)
	if starts, _ := ta.loops.counts(); starts != 0 {
		t.Fatalf("starts = %d without running loops, want 0", starts)
	}

	connected(t, ta)
	ta.stop()
	ta.redeliverLater()
	time.Sleep(20 * time.Millisecond)
	if starts, _ := ta.loops.counts(); starts != 1 {
		t.Fatalf("starts = %d after close, want 1", starts)
	}
}
