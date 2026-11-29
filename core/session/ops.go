// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// The serial adapter worker: Connect, Disconnect, Unlink and Close run one at a time in the order Distill's commands arrived.

package session

import (
	"sync"
	"time"
)

type opKind int

const (
	opConnect opKind = iota + 1
	opDisconnect
	opTerminal
	opUnlink
)

type queuedOp struct {
	kind opKind
	run  func()
	done chan struct{}
}

// opQueue is a list the engine can append to without ever blocking. Operations that have not started merge: a queued Connect
// is overwritten by a following Disconnect, a repeated kind is dropped, so the list never holds more than a Disconnect and a
// Connect (plus one terminal operation). A blocked adapter call therefore cannot make the engine wait behind a full channel.
type opQueue struct {
	mu    sync.Mutex
	items []queuedOp
	kick  chan struct{}
}

func newOpQueue() *opQueue { return &opQueue{kick: make(chan struct{}, 1)} }

func (q *opQueue) wake() {
	select {
	case q.kick <- struct{}{}:
	default:
	}
}

func (q *opQueue) push(kind opKind, run func()) {
	q.mu.Lock()
	if n := len(q.items); kind == opDisconnect && n > 0 && q.items[n-1].kind == opConnect {
		q.items = q.items[:n-1]
	}
	if n := len(q.items); n == 0 || q.items[n-1].kind != kind {
		q.items = append(q.items, queuedOp{kind: kind, run: run})
	}
	q.mu.Unlock()
	q.wake()
}

// pushTerminal drops everything that has not started and queues the operation that ends the session; done is closed when it ran.
// A queued unlink is the one operation it never drops: the owner asked to log this device out, and a later close or shutdown
// must not cancel that.
func (q *opQueue) pushTerminal(run func(), done chan struct{}) { q.pushEnding(opTerminal, run, done) }

// pushUnlink queues the logout like a terminal operation, and later terminal operations queue behind it.
func (q *opQueue) pushUnlink(run func(), done chan struct{}) { q.pushEnding(opUnlink, run, done) }

func (q *opQueue) pushEnding(kind opKind, run func(), done chan struct{}) {
	q.mu.Lock()
	var kept []queuedOp
	for _, op := range q.items {
		if op.kind == opUnlink {
			kept = append(kept, op)
		}
	}
	q.items = append(kept, queuedOp{kind: kind, run: run, done: done})
	q.mu.Unlock()
	q.wake()
}

func (q *opQueue) pop() (queuedOp, bool) {
	q.mu.Lock()
	defer q.mu.Unlock()
	if len(q.items) == 0 {
		return queuedOp{}, false
	}
	op := q.items[0]
	q.items = q.items[1:]
	return op, true
}

func (s *Session) runOps() {
	for {
		select {
		case <-s.done:
			return
		default:
		}
		op, ok := s.ops.pop()
		if !ok {
			select {
			case <-s.ops.kick:
			case <-s.done:
				return
			}
			continue
		}
		op.run()
		if op.done != nil {
			close(op.done)
		}
	}
}

// runTerminal queues an operation that ends the session and waits for it for at most bound. While it waits it keeps
// answering the adapter's events (a delivery is refused), so a library handler never blocks on an engine that does not read.
func (s *Session) runTerminal(run func(), bound time.Duration) bool {
	done := make(chan struct{})
	s.ops.pushTerminal(run, done)
	return s.waitFor(done, bound)
}

func (s *Session) waitFor(done <-chan struct{}, bound time.Duration) bool {
	expired := s.cfg.After(bound)
	for {
		select {
		case <-done:
			return true
		case <-expired:
			return false
		case e := <-s.inbox:
			if r, ok := e.(deliverRequest); ok {
				r.reply <- false
			}
		}
	}
}
