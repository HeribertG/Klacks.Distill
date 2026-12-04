// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package session

import (
	"bytes"
	"context"
	"slices"
	"testing"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

func queued(q *opQueue) []opKind {
	q.mu.Lock()
	defer q.mu.Unlock()
	var kinds []opKind
	for _, item := range q.items {
		kinds = append(kinds, item.kind)
	}
	return kinds
}

func TestTheQueueMergesOperationsThatHaveNotStarted(t *testing.T) {
	const c, d = opConnect, opDisconnect
	cases := []struct {
		name string
		in   []opKind
		want []opKind
	}{
		{"connect twice", []opKind{c, c}, []opKind{c}},
		{"disconnect twice", []opKind{d, d}, []opKind{d}},
		{"a disconnect overwrites a queued connect", []opKind{c, d}, []opKind{d}},
		{"a connect after a disconnect stays", []opKind{d, c}, []opKind{d, c}},
		{"connect, disconnect, connect", []opKind{c, d, c}, []opKind{d, c}},
		{"disconnect, connect, disconnect", []opKind{d, c, d}, []opKind{d}},
		{"a long alternation stays at two", slices.Repeat([]opKind{d, c}, 50), []opKind{d, c}},
	}
	for _, tc := range cases {
		t.Run(tc.name, func(t *testing.T) {
			q := newOpQueue()
			for _, kind := range tc.in {
				q.push(kind, func() {})
			}
			if got := queued(q); !slices.Equal(got, tc.want) {
				t.Fatalf("got %v, want %v", got, tc.want)
			}
		})
	}
}

func TestATerminalOperationClearsWhatIsQueuedAndKeepsTheOrderBehindIt(t *testing.T) {
	q := newOpQueue()
	q.push(opDisconnect, func() {})
	q.push(opConnect, func() {})
	q.pushTerminal(func() {}, make(chan struct{}))
	if got := queued(q); !slices.Equal(got, []opKind{opTerminal}) {
		t.Fatalf("got %v", got)
	}
	q.push(opConnect, func() {})
	if got := queued(q); !slices.Equal(got, []opKind{opTerminal, opConnect}) {
		t.Fatalf("an operation pushed behind a terminal one must not merge into it: %v", got)
	}
}

func TestAQueuedUnlinkSurvivesEveryLaterTerminalOperation(t *testing.T) {
	q := newOpQueue()
	q.push(opDisconnect, func() {})
	q.push(opConnect, func() {})
	q.pushUnlink(func() {}, make(chan struct{}))
	if got := queued(q); !slices.Equal(got, []opKind{opUnlink}) {
		t.Fatalf("an unlink clears what is queued before it: %v", got)
	}
	q.pushTerminal(func() {}, make(chan struct{}))
	if got := queued(q); !slices.Equal(got, []opKind{opUnlink, opTerminal}) {
		t.Fatalf("a later terminal operation must queue behind the unlink, not replace it: %v", got)
	}
	q.pushTerminal(func() {}, make(chan struct{}))
	if got := queued(q); !slices.Equal(got, []opKind{opUnlink, opTerminal}) {
		t.Fatalf("a second terminal operation replaces the first, never the unlink: %v", got)
	}
}

func TestAnOperationIsNeverRunTwiceNorLost(t *testing.T) {
	q := newOpQueue()
	var ran []int
	q.push(opConnect, func() { ran = append(ran, 1) })
	q.push(opDisconnect, func() { ran = append(ran, 2) })
	q.push(opConnect, func() { ran = append(ran, 3) })
	for {
		op, ok := q.pop()
		if !ok {
			break
		}
		op.run()
	}
	if !slices.Equal(ran, []int{2, 3}) {
		t.Fatalf("ran %v", ran)
	}
}

func acquirable(s *Session, within time.Duration) bool {
	ctx, cancel := context.WithTimeout(context.Background(), within)
	defer cancel()
	if !s.gate.Acquire(ctx, nil) {
		return false
	}
	s.gate.Release()
	return true
}

func TestTheWindowOfOneStaysClosedUnderACancelledDeliverUntilTheSessionEnds(t *testing.T) {
	const shortWait, longWait = 50 * time.Millisecond, 2 * time.Second
	var out bytes.Buffer
	s := New(Config{Now: time.Now, After: time.After}, nil, contract.NewWriter(&out))
	ctx, cancel := context.WithCancel(context.Background())
	returned := make(chan bool, 1)
	go func() { returned <- s.deliver(ctx, contract.Message{}) }()
	for len(s.inbox) == 0 {
		time.Sleep(time.Millisecond)
	}
	cancel()
	if <-returned {
		t.Fatal("a cancelled delivery returns false")
	}
	if acquirable(s, shortWait) {
		t.Fatal("the window opened although the engine never answered the message that was handed over")
	}
	close(s.done)
	if !acquirable(s, longWait) {
		t.Fatal("the window stayed closed after the session ended: the waiter of the cancelled delivery never let go")
	}
}

func TestADeliveryWhileAMessageStillWaitsIsRefusedAndNothingIsWritten(t *testing.T) {
	var out bytes.Buffer
	s := New(Config{Now: time.Now, After: time.After}, nil, contract.NewWriter(&out))
	s.preview = true
	s.pending = &pending{seq: 1}
	reply := make(chan bool, 1)
	s.onDeliver(deliverRequest{message: contract.Message{
		ExternalID: "O7TBTSPXUPELZV7TGQG6QVAQKE:3EB0A1B2C3D4E5F60001",
		Chat:       contract.Chat{Key: "O7TBTSPXUPELZV7TGQG6QVAQKE", Kind: contract.ChatDirect},
		Sender:     contract.Sender{Key: "O7TBTSPXUPELZV7TGQG6QVAQKE", NameSource: contract.NameNone},
		Context:    contract.ContextDirect, SentUTC: "2026-11-28T08:05:00Z", ServerUTC: "2026-11-28T08:05:01Z",
		ContentKind: contract.KindText,
	}, reply: reply})
	select {
	case ok := <-reply:
		if ok {
			t.Fatal("a second message must not be accepted while one waits for its answer")
		}
	default:
		t.Fatal("the second message was taken although one still waits for its answer")
	}
	if out.Len() != 0 || s.pending.seq != 1 {
		t.Fatalf("written %q, pending %+v", out.String(), s.pending)
	}
}
