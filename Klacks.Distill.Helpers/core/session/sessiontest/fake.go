// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package sessiontest has a scripted fake adapter and a pipe harness for the engine's tests.
package sessiontest

import (
	"bufio"
	"context"
	"encoding/json"
	"io"
	"sync"
	"testing"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
)

const (
	readTimeout  = 2 * time.Second
	pollInterval = 5 * time.Millisecond
)

// Fake is an adapter whose behaviour is given by functions; nil functions do nothing.
type Fake struct {
	mu           sync.Mutex
	Events       session.Events
	Self         *contract.Self
	OpenErr      error
	OnLink       func(f *Fake, method, phone string)
	OnCancel     func(f *Fake)
	OnConnect    func(f *Fake)
	OnUnlink     func(f *Fake) bool
	AfterOpen    func(f *Fake)
	OnDisconnect func(f *Fake)
	Calls        []string
	gates        map[string]chan struct{}
	active       int
	overlapped   bool
}

func (f *Fake) record(call string) {
	f.mu.Lock()
	f.Calls = append(f.Calls, call)
	f.mu.Unlock()
}

// begin marks a connection-lifecycle call (Connect, Disconnect, Unlink, Close) as running; two of them at once are an overlap.
func (f *Fake) begin() func() {
	f.mu.Lock()
	f.active++
	if f.active > 1 {
		f.overlapped = true
	}
	f.mu.Unlock()
	return func() {
		f.mu.Lock()
		f.active--
		f.mu.Unlock()
	}
}

// Overlapped reports whether two lifecycle calls ever ran at the same time.
func (f *Fake) Overlapped() bool {
	f.mu.Lock()
	defer f.mu.Unlock()
	return f.overlapped
}

// CallList returns a copy of the recorded adapter calls (safe while the engine runs).
func (f *Fake) CallList() []string {
	f.mu.Lock()
	defer f.mu.Unlock()
	return append([]string(nil), f.Calls...)
}

func (f *Fake) Open(_ context.Context, _ session.StartParams, ev session.Events) (*contract.Self, error) {
	f.record("open")
	f.Events = ev
	if f.AfterOpen != nil && f.OpenErr == nil {
		go f.AfterOpen(f)
	}
	return f.Self, f.OpenErr
}

// Link runs OnLink and returns; with OnCancel set it then stays pending like a real link until the engine cancels ctx, and runs OnCancel.
func (f *Fake) Link(ctx context.Context, method, phone string) {
	f.record("link")
	if f.OnLink != nil {
		f.OnLink(f, method, phone)
	}
	if f.OnCancel != nil {
		<-ctx.Done()
		f.record("cancelLink")
		f.OnCancel(f)
	}
}

func (f *Fake) Connect(context.Context) {
	defer f.begin()()
	f.record("connect")
	if f.OnConnect != nil {
		f.OnConnect(f)
	}
}

func (f *Fake) Disconnect() {
	defer f.begin()()
	if f.OnDisconnect != nil {
		f.OnDisconnect(f)
	}
	f.record("disconnect")
}

func (f *Fake) Unlink(context.Context) bool {
	defer f.begin()()
	f.record("unlink")
	return f.OnUnlink != nil && f.OnUnlink(f)
}

func (f *Fake) Close() {
	defer f.begin()()
	f.record("close")
}

// WaitForCall waits up to two seconds until the adapter call has been recorded.
func (f *Fake) WaitForCall(t *testing.T, call string) {
	t.Helper()
	deadline := time.Now().Add(readTimeout)
	for time.Now().Before(deadline) {
		for _, c := range f.CallList() {
			if c == call {
				return
			}
		}
		time.Sleep(pollInterval)
	}
	t.Fatalf("the adapter call %q never happened: %v", call, f.CallList())
}

// Gate returns a channel a script can wait on; Release(name) releases it.
func (f *Fake) Gate(name string) chan struct{} {
	f.mu.Lock()
	defer f.mu.Unlock()
	if f.gates == nil {
		f.gates = map[string]chan struct{}{}
	}
	if f.gates[name] == nil {
		f.gates[name] = make(chan struct{})
	}
	return f.gates[name]
}

func (f *Fake) Release(name string) { close(f.Gate(name)) }

// Harness runs an engine over pipes. Timers: durations listed in Fire fire at once, others never.
type Harness struct {
	T     *testing.T
	In    *io.PipeWriter
	Out   *bufio.Reader
	Ticks chan time.Time
	Done  chan int
	Fake  *Fake

	timers *manualTimers
}

type manualTimers struct {
	mu     sync.Mutex
	manual map[time.Duration]bool
	chans  map[time.Duration]chan time.Time
}

func (m *manualTimers) set(d time.Duration, c chan time.Time) {
	m.mu.Lock()
	m.chans[d] = c
	m.mu.Unlock()
}

func (m *manualTimers) get(d time.Duration) chan time.Time {
	m.mu.Lock()
	defer m.mu.Unlock()
	return m.chans[d]
}

// Fire releases the newest manual timer of duration d; it waits up to two seconds for the engine to create it.
func (h *Harness) Fire(d time.Duration) {
	h.T.Helper()
	deadline := time.Now().Add(readTimeout)
	for time.Now().Before(deadline) {
		if c := h.timers.get(d); c != nil {
			c <- FixedNow.Add(d)
			return
		}
		time.Sleep(pollInterval)
	}
	h.T.Fatalf("no timer of %v was created", d)
}

var FixedNow = time.Date(2026, 11, 28, 8, 0, 0, 0, time.UTC)

// Start runs an engine whose timers for the listed durations fire at once and all others never.
func Start(t *testing.T, fake *Fake, hello contract.Hello, fire ...time.Duration) *Harness {
	t.Helper()
	return start(t, fake, hello, fire, nil)
}

// StartManual runs an engine whose timers for the listed durations fire only when the test calls Fire.
func StartManual(t *testing.T, fake *Fake, hello contract.Hello, manual ...time.Duration) *Harness {
	t.Helper()
	return start(t, fake, hello, nil, manual)
}

func start(t *testing.T, fake *Fake, hello contract.Hello, fire, manual []time.Duration) *Harness {
	t.Helper()
	inR, inW := io.Pipe()
	outR, outW := io.Pipe()
	ticks := make(chan time.Time)
	fires := map[time.Duration]bool{}
	for _, d := range fire {
		fires[d] = true
	}
	timers := &manualTimers{manual: map[time.Duration]bool{}, chans: map[time.Duration]chan time.Time{}}
	for _, d := range manual {
		timers.manual[d] = true
	}
	cfg := session.Config{
		Hello: hello,
		Now:   func() time.Time { return FixedNow },
		After: func(d time.Duration) <-chan time.Time {
			c := make(chan time.Time, 1)
			if fires[d] {
				c <- FixedNow.Add(d)
			}
			if timers.manual[d] {
				timers.set(d, c)
			}
			return c
		},
		HeartbeatTicks: ticks,
		CheckStore:     func(string) error { return nil },
		Log:            nil,
	}
	h := &Harness{T: t, In: inW, Out: bufio.NewReader(outR), Ticks: ticks, Done: make(chan int, 1), Fake: fake, timers: timers}
	go func() {
		code := session.New(cfg, fake, contract.NewWriter(outW)).Run(context.Background(), inR)
		_ = outW.Close()
		h.Done <- code
	}()
	t.Cleanup(func() { _ = inW.Close() })
	return h
}

func (h *Harness) Send(line string) {
	h.T.Helper()
	if _, err := h.In.Write([]byte(line + "\n")); err != nil {
		h.T.Fatalf("write: %v", err)
	}
}

// Next reads the next helper line within two seconds and returns it decoded.
func (h *Harness) Next() map[string]any {
	h.T.Helper()
	type result struct {
		line string
		err  error
	}
	c := make(chan result, 1)
	go func() {
		l, err := h.Out.ReadString('\n')
		c <- result{l, err}
	}()
	select {
	case r := <-c:
		if r.err != nil {
			h.T.Fatalf("read: %v", r.err)
		}
		var m map[string]any
		if err := json.Unmarshal([]byte(r.line), &m); err != nil {
			h.T.Fatalf("not json: %q", r.line)
		}
		return m
	case <-time.After(readTimeout):
		h.T.Fatal("no helper line within 2 s")
		return nil
	}
}

func (h *Harness) Exit() int {
	h.T.Helper()
	select {
	case code := <-h.Done:
		return code
	case <-time.After(readTimeout):
		h.T.Fatal("helper did not exit")
		return -1
	}
}
