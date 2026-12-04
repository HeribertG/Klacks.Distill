// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package session_test

import (
	"context"
	"fmt"
	"slices"
	"testing"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session/sessiontest"
)

const (
	floodPairs        = 100
	concurrentSenders = 20
	engineWait        = 2 * time.Second
)

func blockedConnect(f *sessiontest.Fake) { <-f.Gate("connect") }

func TestACancelledDeliverStillHoldsTheWindowOfOne(t *testing.T) {
	fake := &sessiontest.Fake{}
	h := started(t, fake)
	ctx, cancel := context.WithCancel(context.Background())
	first := make(chan bool, 1)
	go func() { first <- fake.Events.Deliver(ctx, anna("eins")) }()
	if got := h.Next(); got["seq"] != float64(1) {
		t.Fatalf("got %v", got)
	}
	cancel()
	if <-first {
		t.Fatal("a cancelled delivery returns false")
	}
	second := make(chan bool, 1)
	go func() { second <- fake.Events.Deliver(context.Background(), anna("zwei")) }()
	time.Sleep(orderingWait)
	h.Send(`{"t":"status"}`)
	if got := h.Next(); got["t"] != "state" {
		t.Fatalf("a second message crossed while the first still waits for its answer: %v", got)
	}
	h.Send(`{"t":"ack","seq":1}`)
	if got := h.Next(); got["seq"] != float64(2) {
		t.Fatalf("the second message must follow the answer to the first: %v", got)
	}
	h.Send(`{"t":"ack","seq":2}`)
	if !<-second {
		t.Fatal("the second message was acknowledged")
	}
}

func TestShutdownWaitsForAConnectThatIsStillRunning(t *testing.T) {
	fake := &sessiontest.Fake{OnConnect: blockedConnect}
	h := started(t, fake)
	h.Send(`{"t":"connect","mode":"stay"}`)
	fake.WaitForCall(t, "connect")
	h.Send(`{"t":"shutdown"}`)
	time.Sleep(orderingWait)
	if slices.Contains(fake.CallList(), "disconnect") {
		t.Fatalf("the shutdown disconnect ran while the connect was still running: %v", fake.CallList())
	}
	fake.Release("connect")
	if got := h.Next(); got["t"] != "bye" {
		t.Fatalf("got %v", got)
	}
	h.Exit()
	if want := []string{"open", "connect", "disconnect", "close"}; !slices.Equal(fake.CallList(), want) {
		t.Fatalf("calls %v, want %v", fake.CallList(), want)
	}
	if fake.Overlapped() {
		t.Fatal("two lifecycle calls ran at once")
	}
}

func TestUnlinkWaitsForAConnectThatIsStillRunning(t *testing.T) {
	fake := &sessiontest.Fake{OnConnect: blockedConnect, OnUnlink: func(*sessiontest.Fake) bool { return true }}
	h := started(t, fake)
	h.Send(`{"t":"connect","mode":"stay"}`)
	fake.WaitForCall(t, "connect")
	h.Send(`{"t":"unlink"}`)
	time.Sleep(orderingWait)
	if slices.Contains(fake.CallList(), "unlink") {
		t.Fatalf("unlink ran while the connect was still running: %v", fake.CallList())
	}
	fake.Release("connect")
	if got := h.Next(); got["t"] != "unlinked" || got["confirmed"] != true {
		t.Fatalf("got %v", got)
	}
	if got := h.Next(); got["t"] != "bye" {
		t.Fatalf("got %v", got)
	}
	h.Exit()
	if fake.Overlapped() {
		t.Fatalf("two lifecycle calls ran at once: %v", fake.CallList())
	}
}

func TestAnUnlinkThatWaitedTooLongBehindAConnectIsNotDroppedByTheClose(t *testing.T) {
	fake := &sessiontest.Fake{Self: owner, OnConnect: blockedConnect, OnUnlink: func(*sessiontest.Fake) bool { return true }}
	h := sessiontest.StartManual(t, fake, hello, session.UnlinkTimeout+time.Second)
	h.Next()
	h.Send(startLine)
	h.Next()
	h.Send(`{"t":"connect","mode":"stay"}`)
	fake.WaitForCall(t, "connect")
	h.Send(`{"t":"unlink"}`)
	h.Fire(session.UnlinkTimeout + time.Second)
	if got := h.Next(); got["t"] != "unlinked" || got["confirmed"] != false {
		t.Fatalf("got %v", got)
	}
	if got := h.Next(); got["t"] != "bye" {
		t.Fatalf("got %v", got)
	}
	time.Sleep(orderingWait)
	fake.Release("connect")
	h.Exit()
	if want := []string{"open", "connect", "unlink", "close"}; !slices.Equal(fake.CallList(), want) {
		t.Fatalf("calls %v, want %v: the unlink that was still queued must run before the close", fake.CallList(), want)
	}
	if fake.Overlapped() {
		t.Fatalf("two lifecycle calls ran at once: %v", fake.CallList())
	}
}

func TestACloseAtTheEndOfStdinDoesNotOverlapARunningConnect(t *testing.T) {
	fake := &sessiontest.Fake{OnConnect: blockedConnect}
	h := started(t, fake)
	h.Send(`{"t":"connect","mode":"stay"}`)
	fake.WaitForCall(t, "connect")
	_ = h.In.Close()
	time.Sleep(orderingWait)
	if slices.Contains(fake.CallList(), "close") {
		t.Fatalf("close ran while the connect was still running: %v", fake.CallList())
	}
	fake.Release("connect")
	h.Exit()
	if fake.Overlapped() {
		t.Fatalf("two lifecycle calls ran at once: %v", fake.CallList())
	}
}

func TestACommandFloodBehindABlockedConnectNeverBlocksTheEngine(t *testing.T) {
	fake := &sessiontest.Fake{OnConnect: blockedConnect}
	h := started(t, fake)
	h.Send(`{"t":"connect","mode":"stay"}`)
	fake.WaitForCall(t, "connect")
	sent := make(chan struct{})
	go func() {
		defer close(sent)
		write := func(line string) { _, _ = h.In.Write([]byte(line + "\n")) }
		for range floodPairs {
			write(`{"t":"disconnect"}`)
			write(`{"t":"connect","mode":"stay"}`)
		}
		write(`{"t":"status"}`)
	}()
	select {
	case <-sent:
	case <-time.After(engineWait):
		t.Fatal("the engine stopped reading commands behind a blocked connect")
	}
	if got := h.Next(); got["t"] != "state" {
		t.Fatalf("got %v", got)
	}
	fake.Release("connect")
	deadline := time.Now().Add(engineWait)
	want := []string{"open", "connect", "disconnect", "connect"}
	for !slices.Equal(fake.CallList(), want) && time.Now().Before(deadline) {
		time.Sleep(5 * time.Millisecond)
	}
	time.Sleep(orderingWait)
	if !slices.Equal(fake.CallList(), want) {
		t.Fatalf("calls %v, want the redundant queued operations merged into %v", fake.CallList(), want)
	}
	if fake.Overlapped() {
		t.Fatal("two lifecycle calls ran at once")
	}
}

func TestConcurrentDeliversCrossOneAtATimeAndInOrder(t *testing.T) {
	fake := &sessiontest.Fake{}
	h := started(t, fake)
	results := make(chan bool, concurrentSenders)
	for range concurrentSenders {
		go func() { results <- fake.Events.Deliver(context.Background(), anna("x")) }()
	}
	for want := 1; want <= concurrentSenders; want++ {
		if got := h.Next(); got["t"] != "message" || got["seq"] != float64(want) {
			t.Fatalf("message %d: got %v", want, got)
		}
		h.Send(`{"t":"status"}`)
		if got := h.Next(); got["t"] != "state" {
			t.Fatalf("a second message crossed before the ack of %d: %v", want, got)
		}
		h.Send(fmt.Sprintf(`{"t":"ack","seq":%d}`, want))
		if !<-results {
			t.Fatalf("message %d was not acknowledged", want)
		}
	}
}

func TestDeliversCrossInTheOrderTheyArrived(t *testing.T) {
	fake := &sessiontest.Fake{}
	h := started(t, fake)
	type outcome struct {
		label string
		ok    bool
	}
	results := make(chan outcome, 3)
	labels := []string{"alpha", "bravo", "charlie"}
	for _, label := range labels {
		go func() { results <- outcome{label, fake.Events.Deliver(context.Background(), anna(label))} }()
		time.Sleep(orderingWait)
	}
	for i, want := range labels {
		got := h.Next()
		if got["previewSource"] != want {
			t.Fatalf("delivery %d: got %v, want %s", i, got["previewSource"], want)
		}
		h.Send(fmt.Sprintf(`{"t":"ack","seq":%d}`, i+1))
		if r := <-results; r.label != want || !r.ok {
			t.Fatalf("answer %d: %+v", i, r)
		}
	}
}
