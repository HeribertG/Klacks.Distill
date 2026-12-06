// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"errors"
	"fmt"
	"strings"
	"sync"
	"testing"
	"time"

	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/netfilter"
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
		name      string
		idle      bool
		event     signalmeow.SignalConnectionEvent
		err       error
		calls     string
		stopped   bool
		restarted bool
	}{
		{"connected", false, signalmeow.SignalConnectionEventConnected, nil, "state connected", false, false},
		{"connected with an idle primary", true, signalmeow.SignalConnectionEventConnected, nil, "state connected | state primaryIdle", false, false},
		{"disconnected", false, signalmeow.SignalConnectionEventDisconnected, nil, "state connecting", false, false},
		{"logged out", false, signalmeow.SignalConnectionEventLoggedOut, nil, "terminal loggedOut", false, false},
		{"499 is outdated and stops", false, signalmeow.SignalConnectionEventError, outdatedErr, "terminal outdated", true, false},
		{"another error retries", false, signalmeow.SignalConnectionEventError, otherErr, "state connecting", false, false},
		{"fatal error is unreachable, stops and restarts", false, signalmeow.SignalConnectionEventFatalError, errors.New("x"), "state unreachable", true, true},
		{"clean shutdown says nothing", false, signalmeow.SignalConnectionCleanShutdown, nil, "", false, false},
	}
	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			ta := newTestAdapter(t)
			connected(t, ta)
			ta.onStatus(tt.event, tt.err, tt.idle)
			if got := joined(ta.rec.list()); got != tt.calls {
				t.Fatalf("calls %q, want %q", got, tt.calls)
			}
			if _, stops := ta.loops.counts(); (stops == 1) != tt.stopped {
				t.Fatalf("stops = %d, stopped want %t", stops, tt.stopped)
			}
			if tt.restarted {
				waitFor(t, "the restart", func() bool { starts, _ := ta.loops.counts(); return starts == 2 })
			}
			ta.Close()
			if starts, _ := ta.loops.counts(); (starts == 2) != tt.restarted {
				t.Fatalf("starts = %d, restarted want %t", starts, tt.restarted)
			}
		})
	}
}

func TestWatchReadsThePrimaryIdleFlagWithTheStatus(t *testing.T) {
	ta := newTestAdapter(t)
	ta.loops.idle = true
	connected(t, ta)
	ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected})
	waitFor(t, "connected and primary idle", func() bool { return joined(ta.rec.list()) == "state connected | state primaryIdle" })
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

func TestA499OnTheChatHandshakeIsOutdatedOnceAndStops(t *testing.T) {
	ta := newTestAdapter(t)
	connected(t, ta)
	ta.onHTTPStatus(netfilter.ChatSocketPath, 200)
	ta.onHTTPStatus(netfilter.ChatSocketPath, statusOutdated)
	ta.onHTTPStatus(netfilter.ChatSocketPath, statusOutdated)
	ta.Close()
	if got := joined(ta.rec.list()); got != "terminal outdated" {
		t.Fatalf("calls %q, want one outdated", got)
	}
	if _, stops := ta.loops.counts(); stops != 1 {
		t.Fatalf("stops = %d, want 1", stops)
	}
	if ta.linkOutdated.Load() {
		t.Fatal("a chat handshake marked the link outdated")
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
	ta.conn.Lock()
	ta.gen++
	ta.conn.Unlock()
	ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected})
	ta.Close()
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

func (f *fakeAfter) wait(i int) time.Duration {
	f.mu.Lock()
	defer f.mu.Unlock()
	return f.waits[i]
}

func TestANackRestartsTheLoopsAtMostEveryFiveMinutes(t *testing.T) {
	ta := newTestAdapter(t)
	timers := &fakeAfter{}
	ta.after = timers.after
	connected(t, ta)
	ta.rec.deliverResult = false

	if ta.handle(directText(peerACI)) {
		t.Fatal("a nacked message must not be acked")
	}
	waitFor(t, "the first restart", func() bool {
		starts, stops := ta.loops.counts()
		return starts == 2 && stops == 1 && !ta.pendingRestart()
	})

	ta.clock.advance(time.Minute)
	ta.handle(directText(peerACI))
	ta.handle(directText(peerACI))
	if timers.count() != 1 {
		t.Fatalf("timers = %d after two nacks inside the interval, want 1", timers.count())
	}
	if starts, _ := ta.loops.counts(); starts != 2 {
		t.Fatalf("starts = %d inside the five minutes, want 2", starts)
	}
	if wait := timers.wait(0); wait != redeliveryInterval-time.Minute {
		t.Fatalf("deferred restart after %v, want %v", wait, redeliveryInterval-time.Minute)
	}
	ta.clock.advance(timers.wait(0))
	timers.fire(0)
	waitFor(t, "the deferred restart", func() bool { starts, stops := ta.loops.counts(); return starts == 3 && stops == 2 })
	if timers.count() != 1 {
		t.Fatalf("timers = %d, want 1", timers.count())
	}
}

func TestANackWithoutAWantedConnectionOrAfterCloseRestartsNothing(t *testing.T) {
	ta := newTestAdapter(t)
	ta.rec.deliverResult = false
	ta.handle(directText(peerACI))
	ta.workers.Wait()
	if starts, _ := ta.loops.counts(); starts != 0 {
		t.Fatalf("starts = %d without a wanted connection, want 0", starts)
	}

	connected(t, ta)
	ta.stop()
	ta.redeliverLater()
	ta.Close()
	if starts, _ := ta.loops.counts(); starts != 1 {
		t.Fatalf("starts = %d after close, want 1", starts)
	}
}

func TestAFailedStartIsUnreachableAndRetriedByTheLimiter(t *testing.T) {
	ta := newTestAdapter(t)
	timers := &fakeAfter{}
	ta.after = timers.after
	ta.loops.failStart = true
	ta.cli = &signalmeow.Client{}
	ta.Connect(context.Background())
	waitFor(t, "the retry and its deferred successor", func() bool { return timers.count() == 1 })
	if starts, _ := ta.loops.counts(); starts != 2 {
		t.Fatalf("starts = %d, want 2 (the start and one immediate retry)", starts)
	}
	if got := joined(ta.rec.list()); got != "state unreachable | state unreachable" {
		t.Fatalf("calls %q", got)
	}
	if timers.wait(0) != redeliveryInterval {
		t.Fatalf("next retry after %v, want %v", timers.wait(0), redeliveryInterval)
	}
	ta.loops.mu.Lock()
	ta.loops.failStart = false
	ta.loops.mu.Unlock()
	ta.clock.advance(redeliveryInterval)
	timers.fire(0)
	waitFor(t, "the third start", func() bool { starts, _ := ta.loops.counts(); return starts == 3 })
	ta.Close()
}

func TestCloseEndsAPendingRestartAndTheWatch(t *testing.T) {
	ta := newTestAdapter(t)
	timers := &fakeAfter{}
	ta.after = timers.after
	connected(t, ta)
	ta.restartMu.Lock()
	ta.lastRestart = ta.clock.now()
	ta.restartMu.Unlock()
	ta.redeliverLater()
	if !ta.pendingRestart() || timers.count() != 1 {
		t.Fatal("no deferred restart scheduled")
	}
	done := make(chan struct{})
	go func() {
		ta.Close()
		close(done)
	}()
	select {
	case <-done:
	case <-time.After(closeWait):
		t.Fatal("Close waited for its whole bound")
	}
	ta.workers.Wait()
	if ta.pendingRestart() {
		t.Fatal("the pending restart survived Close")
	}
	if starts, stops := ta.loops.counts(); starts != 1 || stops != 1 {
		t.Fatalf("starts %d stops %d, want 1 and 1", starts, stops)
	}
}

func TestANackDuringUnlinkDoesNotRestartTheLoops(t *testing.T) {
	ta := newTestAdapter(t)
	ta.cli = &signalmeow.Client{}
	go connectWhenStarted(ta)
	sent := false
	ok := ta.whileUnlinking(context.Background(), func() error {
		sent = ta.isUnlinking()
		ta.redeliverLater()
		waitFor(t, "the refused restart", func() bool { return !ta.pendingRestart() })
		return nil
	})
	if !ok || !sent {
		t.Fatalf("unlink %t, unlinking window open during send %t", ok, sent)
	}
	if ta.isUnlinking() || ta.unlinkPending.Load() {
		t.Fatal("the unlinking window stayed open")
	}
	if starts, _ := ta.loops.counts(); starts != 1 {
		t.Fatalf("starts = %d, want 1", starts)
	}
	ta.Close()
}

func TestUnlinkGivesUpWhenTheConnectionDoesNotComeUp(t *testing.T) {
	ta := newTestAdapter(t)
	ta.cli = &signalmeow.Client{}
	ctx, cancel := context.WithTimeout(context.Background(), 50*time.Millisecond)
	defer cancel()
	called := false
	if ta.whileUnlinking(ctx, func() error { called = true; return nil }) || called {
		t.Fatal("unlink sent without a connection")
	}
	if ta.unlinkPending.Load() {
		t.Fatal("unlinkPending stayed set")
	}
	ta.Close()
}

func TestUnlinkDeviceUsesTheCurrentClient(t *testing.T) {
	ta := newTestAdapter(t)
	if ta.unlinkDevice(context.Background()) {
		t.Fatal("an unlinked adapter confirmed an unlink")
	}
	ta.cli = &signalmeow.Client{Store: &store.Device{}}
	go connectWhenStarted(ta)
	if ta.unlinkDevice(context.Background()) {
		t.Fatal("an unlink without an authed socket was confirmed")
	}
	ta.Close()
}

// connectWhenStarted reports the first start's connection; it runs beside the code under test and never calls t.
func connectWhenStarted(ta *testAdapter) {
	deadline := time.Now().Add(settleWait)
	for time.Now().Before(deadline) {
		if starts, _ := ta.loops.counts(); starts >= 1 {
			ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected})
			return
		}
		time.Sleep(time.Millisecond)
	}
}

func TestNoWorkStartsOnceCloseHasBegun(t *testing.T) {
	ta := newTestAdapter(t)
	connected(t, ta)
	ta.Close()
	ran := false
	if ta.spawn(func() { ran = true }) || ran {
		t.Fatal("spawn ran work after Close")
	}
	ta.onHTTPStatus(netfilter.ChatSocketPath, statusOutdated)
	ta.workers.Wait()
	if got := joined(ta.rec.list()); got != "" {
		t.Fatalf("calls %q after Close", got)
	}
	ta.wanted.Store(true)
	ta.requestRestart()
	if ta.pendingRestart() {
		t.Fatal("a restart stayed pending after Close")
	}
	ta.cli = &signalmeow.Client{}
	ta.conn.Lock()
	ta.startLocked()
	running := ta.running
	ta.conn.Unlock()
	if running {
		t.Fatal("loops started after Close")
	}
	if starts, stops := ta.loops.counts(); starts != 2 || stops != 2 {
		t.Fatalf("starts %d stops %d, want the late start stopped again", starts, stops)
	}
}

// firedAfter returns timers that have already fired, so checkLiveness decides at once.
func firedAfter(time.Duration) <-chan time.Time {
	ch := make(chan time.Time, 1)
	ch <- time.Time{}
	return ch
}

func currentGen(ta *testAdapter) int {
	ta.conn.Lock()
	defer ta.conn.Unlock()
	return ta.gen
}

func armedGen(ta *testAdapter) int {
	ta.conn.Lock()
	defer ta.conn.Unlock()
	return ta.liveArmed
}

func TestTheFirstConnectedOfAGenerationArmsTheLivenessCheckAndSilenceTrips(t *testing.T) {
	ta := newTestAdapter(t)
	timers := &fakeAfter{}
	ta.after = timers.after
	connected(t, ta)
	ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected})
	waitFor(t, "the liveness timer", func() bool { return timers.count() == 1 })
	if timers.wait(0) != livenessWait || livenessWait != 30*time.Second {
		t.Fatalf("liveness wait %v, want 30 s", timers.wait(0))
	}
	waitFor(t, "connected", func() bool { return ta.connected.Load() })
	timers.fire(0)
	waitFor(t, "the trip", func() bool { return ta.tripped.Load() == 1 })
	if !strings.Contains(ta.stderr.String(), `"code":"protocolError"`) {
		t.Fatalf("stderr %q, want protocolError before the trip", ta.stderr.String())
	}
}

func TestALaterConnectedOfTheSameGenerationDoesNotArmAgain(t *testing.T) {
	ta := newTestAdapter(t)
	timers := &fakeAfter{}
	ta.after = timers.after
	connected(t, ta)
	ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected})
	ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventDisconnected})
	ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected})
	waitFor(t, "all statuses", func() bool {
		return joined(ta.rec.list()) == "state connected | state connecting | state connected"
	})
	ta.Close()
	if n := timers.count(); n != 1 {
		t.Fatalf("liveness timers = %d, want 1: the capabilities PUT is sent once per StartReceiveLoops", n)
	}
}

func TestAnAllowedRequestKeepsTheGenerationAliveEvenBeforeConnected(t *testing.T) {
	ta := newTestAdapter(t)
	ta.after = firedAfter
	connected(t, ta)
	ta.onRequest("PUT", "/v1/devices/capabilities")
	ta.connected.Store(true)
	ta.checkLiveness(currentGen(ta), false)
	if n := ta.tripped.Load(); n != 0 {
		t.Fatalf("tripped %d times after the capabilities PUT", n)
	}
}

func TestOnlyAnAllowedRequestCountsAsLiveness(t *testing.T) {
	ta := newTestAdapter(t)
	ta.after = firedAfter
	connected(t, ta)
	ta.onRequest("GET", "/v2/config")
	ta.connected.Store(true)
	ta.checkLiveness(currentGen(ta), false)
	if n := ta.tripped.Load(); n != 1 {
		t.Fatalf("tripped %d times; a warned request is no proof that the tripwire reads the allowed ones", n)
	}
}

func TestANewGenerationNeedsItsOwnLivenessProof(t *testing.T) {
	ta := newTestAdapter(t)
	ta.after = firedAfter
	connected(t, ta)
	ta.onRequest("PUT", "/v1/devices/capabilities")
	ta.conn.Lock()
	ta.stopLocked()
	ta.startLocked()
	ta.conn.Unlock()
	ta.connected.Store(true)
	ta.checkLiveness(currentGen(ta), false)
	if n := ta.tripped.Load(); n != 1 {
		t.Fatalf("tripped %d times; the previous generation's request counted for the new one", n)
	}
}

func TestAStaleGenerationOrAClosedAdapterEndsTheLivenessCheck(t *testing.T) {
	ta := newTestAdapter(t)
	ta.after = firedAfter
	connected(t, ta)
	ta.connected.Store(true)
	ta.checkLiveness(currentGen(ta)-1, false)
	if n := ta.tripped.Load(); n != 0 {
		t.Fatalf("a stale generation tripped %d times", n)
	}
	closed := newTestAdapter(t)
	closed.after = func(time.Duration) <-chan time.Time { return make(chan time.Time) }
	connected(t, closed)
	closed.connected.Store(true)
	closed.stop()
	closed.checkLiveness(currentGen(closed), false)
	if n := closed.tripped.Load(); n != 0 {
		t.Fatalf("a closed adapter tripped %d times", n)
	}
}

func TestADisconnectedGenerationIsDisarmedAndArmedAgainByTheNextConnected(t *testing.T) {
	ta := newTestAdapter(t)
	timers := &fakeAfter{}
	ta.after = timers.after
	connected(t, ta)
	ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected})
	waitFor(t, "the liveness timer", func() bool { return timers.count() == 1 })
	ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventDisconnected})
	waitFor(t, "disconnected", func() bool { return joined(ta.rec.list()) == "state connected | state connecting" })
	timers.fire(0)
	waitFor(t, "the disarm", func() bool { return armedGen(ta) == 0 })
	if n := ta.tripped.Load(); n != 0 {
		t.Fatalf("a disconnected generation tripped %d times", n)
	}
	ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected})
	waitFor(t, "the second liveness timer", func() bool { return timers.count() == 2 })
	waitFor(t, "connected again", func() bool { return ta.connected.Load() })
	timers.fire(1)
	waitFor(t, "the restart", func() bool { starts, stops := ta.loops.counts(); return starts == 2 && stops == 1 })
	if n := ta.tripped.Load(); n != 0 {
		t.Fatalf("a silent re-armed window tripped %d times, want a restart", n)
	}
	ta.loops.send(signalmeow.SignalConnectionStatus{Event: signalmeow.SignalConnectionEventConnected})
	waitFor(t, "the new generation's liveness timer", func() bool { return timers.count() == 3 })
	waitFor(t, "connected in the new generation", func() bool { return ta.connected.Load() })
	timers.fire(2)
	waitFor(t, "the trip in the first window of the new generation", func() bool { return ta.tripped.Load() == 1 })
}

func TestASilentReArmedWindowRestartsAndASilentFirstWindowTrips(t *testing.T) {
	for _, rearmed := range []bool{false, true} {
		ta := newTestAdapter(t)
		ta.after = firedAfter
		connected(t, ta)
		ta.connected.Store(true)
		ta.checkLiveness(currentGen(ta), rearmed)
		if rearmed {
			waitFor(t, "the restart", func() bool { starts, _ := ta.loops.counts(); return starts == 2 })
		}
		ta.Close()
		starts, _ := ta.loops.counts()
		if n := ta.tripped.Load(); (n == 1) == rearmed || (starts == 2) != rearmed {
			t.Fatalf("rearmed %t: tripped %d, starts %d", rearmed, n, starts)
		}
	}
}
