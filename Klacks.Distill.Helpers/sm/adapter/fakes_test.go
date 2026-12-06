// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"bytes"
	"context"
	"errors"
	"fmt"
	"io"
	"strings"
	"sync"
	"sync/atomic"
	"testing"
	"time"

	"github.com/google/uuid"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/types"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

var (
	adapterIDKey = bytes.Repeat([]byte{9}, 32)
	adapterNow   = time.Date(2026, 12, 6, 10, 0, 0, 0, time.UTC)
	settleWait   = 2 * time.Second
)

// recorder is a fake session.Events that records every call as one line.
type recorder struct {
	mu            sync.Mutex
	calls         []string
	deliverResult bool
	lastMessage   contract.Message
}

func newRecorder() *recorder { return &recorder{deliverResult: true} }

func (r *recorder) record(call string) {
	r.mu.Lock()
	r.calls = append(r.calls, call)
	r.mu.Unlock()
}

// list returns the calls without the traffic ticks.
func (r *recorder) list() []string {
	r.mu.Lock()
	defer r.mu.Unlock()
	var out []string
	for _, c := range r.calls {
		if c != "traffic" {
			out = append(out, c)
		}
	}
	return out
}

func (r *recorder) count(call string) int {
	r.mu.Lock()
	defer r.mu.Unlock()
	n := 0
	for _, c := range r.calls {
		if c == call {
			n++
		}
	}
	return n
}

func (r *recorder) Deliver(_ context.Context, m contract.Message) bool {
	r.mu.Lock()
	r.lastMessage = m
	result := r.deliverResult
	r.mu.Unlock()
	r.record(fmt.Sprintf("deliver %s %s name=%s source=%s label=%s", m.Chat.Kind, m.Context, m.Sender.Name, m.Sender.NameSource, m.Chat.Label))
	return result
}

func (r *recorder) Revoked(_ string, direct bool) { r.record(fmt.Sprintf("revoked direct=%t", direct)) }
func (r *recorder) State(state string)            { r.record("state " + state) }
func (r *recorder) Terminal(state string, _ time.Time) {
	r.record("terminal " + state)
}
func (r *recorder) LinkStep(display, data string, expires time.Time) {
	r.record(fmt.Sprintf("linkStep %s %s %s", display, data, expires.Format(time.RFC3339)))
}
func (r *recorder) Linked(self contract.Self) { r.record("linked " + self.PhoneLast2) }
func (r *recorder) LinkFailed(reason string)  { r.record("linkFailed " + reason) }
func (r *recorder) QueueComplete()            { r.record("queueComplete") }
func (r *recorder) Traffic(time.Time)         { r.record("traffic") }

// fakeLookups counts the library reads; recipients maps an ACI to its local row.
type fakeLookups struct {
	mu         sync.Mutex
	recipients map[uuid.UUID]*types.Recipient
	fetched    map[uuid.UUID]*types.Recipient
	groupTitle string
	groupErr   error
	reads      map[string]int
}

func newFakeLookups() *fakeLookups {
	return &fakeLookups{recipients: map[uuid.UUID]*types.Recipient{}, fetched: map[uuid.UUID]*types.Recipient{}, reads: map[string]int{}}
}

func (f *fakeLookups) read(kind string) {
	f.mu.Lock()
	f.reads[kind]++
	f.mu.Unlock()
}

func (f *fakeLookups) reads0(kind string) int {
	f.mu.Lock()
	defer f.mu.Unlock()
	return f.reads[kind]
}

func (f *fakeLookups) lookups() lookups {
	return lookups{
		recipient: func(_ context.Context, aci uuid.UUID) (*types.Recipient, error) {
			f.read("recipient")
			f.mu.Lock()
			defer f.mu.Unlock()
			if r, ok := f.recipients[aci]; ok {
				return r, nil
			}
			return &types.Recipient{ACI: aci}, nil
		},
		contact: func(_ context.Context, aci uuid.UUID) (*types.Recipient, error) {
			f.read("contact")
			f.mu.Lock()
			defer f.mu.Unlock()
			if r, ok := f.fetched[aci]; ok {
				return r, nil
			}
			return &types.Recipient{ACI: aci}, nil
		},
		group: func(_ context.Context, _ string) (string, error) {
			f.read("group")
			f.mu.Lock()
			defer f.mu.Unlock()
			return f.groupTitle, f.groupErr
		},
	}
}

// fakeLoops replaces the library's receive loops: every start hands out a fresh status channel.
type fakeLoops struct {
	mu        sync.Mutex
	starts    int
	stops     int
	channels  []chan signalmeow.SignalConnectionStatus
	closed    map[int]bool
	idle      bool
	failStart bool
}

var errStartFailed = errors.New("start failed")

func (f *fakeLoops) start(context.Context) (chan signalmeow.SignalConnectionStatus, error) {
	f.mu.Lock()
	defer f.mu.Unlock()
	f.starts++
	if f.failStart {
		return nil, errStartFailed
	}
	ch := make(chan signalmeow.SignalConnectionStatus, 8)
	f.channels = append(f.channels, ch)
	return ch, nil
}

func (f *fakeLoops) stop() {
	f.mu.Lock()
	defer f.mu.Unlock()
	f.stops++
	f.closeLocked(len(f.channels) - 1)
}

func (f *fakeLoops) closeLocked(i int) {
	if i < 0 || f.closed[i] {
		return
	}
	if f.closed == nil {
		f.closed = map[int]bool{}
	}
	f.closed[i] = true
	close(f.channels[i])
}

func (f *fakeLoops) counts() (int, int) {
	f.mu.Lock()
	defer f.mu.Unlock()
	return f.starts, f.stops
}

func (f *fakeLoops) send(status signalmeow.SignalConnectionStatus) {
	f.mu.Lock()
	ch := f.channels[len(f.channels)-1]
	f.mu.Unlock()
	ch <- status
}

type clock struct {
	mu sync.Mutex
	at time.Time
}

func (c *clock) now() time.Time {
	c.mu.Lock()
	defer c.mu.Unlock()
	return c.at
}

func (c *clock) advance(d time.Duration) {
	c.mu.Lock()
	c.at = c.at.Add(d)
	c.mu.Unlock()
}

type testAdapter struct {
	*Adapter
	rec     *recorder
	look    *fakeLookups
	loops   *fakeLoops
	clock   *clock
	stderr  *syncBuffer
	tripped *atomic.Int32
}

type syncBuffer struct {
	mu sync.Mutex
	b  bytes.Buffer
}

func (s *syncBuffer) Write(p []byte) (int, error) {
	s.mu.Lock()
	defer s.mu.Unlock()
	return s.b.Write(p)
}

func (s *syncBuffer) String() string {
	s.mu.Lock()
	defer s.mu.Unlock()
	return s.b.String()
}

// newTestAdapter builds an adapter on fakes only: no store, no client, no network.
func newTestAdapter(t *testing.T) *testAdapter {
	t.Helper()
	c := &clock{at: adapterNow}
	stderr := &syncBuffer{}
	tripped := new(atomic.Int32)
	a := New(logsink.New(stderr, c.now), c.now, func() { tripped.Add(1) })
	t.Cleanup(a.stop)
	rec, look, loops := newRecorder(), newFakeLookups(), &fakeLoops{}
	a.events, a.idKey = rec, adapterIDKey
	a.own, a.ownDevice = ownACI, 2
	a.names = newNames(look.lookups(), c.now)
	a.startLib, a.stopLib = loops.start, loops.stop
	a.primaryIdle = func() bool {
		loops.mu.Lock()
		defer loops.mu.Unlock()
		return loops.idle
	}
	return &testAdapter{Adapter: a, rec: rec, look: look, loops: loops, clock: c, stderr: stderr, tripped: tripped}
}

func waitFor(t *testing.T, what string, cond func() bool) {
	t.Helper()
	deadline := time.Now().Add(settleWait)
	for !cond() {
		if time.Now().After(deadline) {
			t.Fatalf("timed out waiting for %s", what)
		}
		time.Sleep(time.Millisecond)
	}
}

func joined(calls []string) string { return strings.Join(calls, " | ") }

func nopSink() *logsink.Sink { return logsink.New(io.Discard, time.Now) }

func logsinkTo(w io.Writer) *logsink.Sink { return logsink.New(w, time.Now) }

func (a *Adapter) isUnlinking() bool {
	a.tripMu.Lock()
	defer a.tripMu.Unlock()
	return a.unlinking
}

func (a *Adapter) pendingRestart() bool {
	a.restartMu.Lock()
	defer a.restartMu.Unlock()
	return a.restartPending
}
