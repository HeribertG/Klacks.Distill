// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package fifolock is a mutex that serves its waiters strictly in the order they arrived, and whose wait can be cancelled.
// Go's sync.Mutex promises no order; the helpers need one (the library's handler is not serialised, so deliveries to Distill
// are ordered here).
package fifolock

import (
	"context"
	"sync"
)

type waiter struct{ granted chan struct{} }

// Lock is the zero-value-ready FIFO mutex.
type Lock struct {
	mu      sync.Mutex
	held    bool
	waiters []*waiter
}

// Lock waits for the lock without a way out.
func (l *Lock) Lock() { l.Acquire(context.Background(), nil) }

// Acquire waits for the lock in arrival order. It returns false, without the lock, when ctx ends or done is closed first
// (done may be nil).
func (l *Lock) Acquire(ctx context.Context, done <-chan struct{}) bool {
	w := l.enqueue()
	if w == nil {
		return true
	}
	select {
	case <-w.granted:
		return true
	case <-ctx.Done():
	case <-done:
	}
	l.leave(w)
	return false
}

// enqueue takes a free lock at once (nil) or joins the queue.
func (l *Lock) enqueue() *waiter {
	l.mu.Lock()
	defer l.mu.Unlock()
	if !l.held && len(l.waiters) == 0 {
		l.held = true
		return nil
	}
	w := &waiter{granted: make(chan struct{})}
	l.waiters = append(l.waiters, w)
	return w
}

// leave takes a cancelled waiter out of the queue; when the lock was handed to it in the same moment, it hands it on.
func (l *Lock) leave(w *waiter) {
	l.mu.Lock()
	select {
	case <-w.granted:
		l.mu.Unlock()
		l.Release()
		return
	default:
	}
	for i, queued := range l.waiters {
		if queued == w {
			l.waiters = append(l.waiters[:i], l.waiters[i+1:]...)
			break
		}
	}
	l.mu.Unlock()
}

// Release hands the lock to the longest waiting caller, or frees it.
func (l *Lock) Release() {
	l.mu.Lock()
	defer l.mu.Unlock()
	if len(l.waiters) == 0 {
		l.held = false
		return
	}
	next := l.waiters[0]
	l.waiters = l.waiters[1:]
	close(next.granted)
}

// Waiting is the number of callers queued behind the holder.
func (l *Lock) Waiting() int {
	l.mu.Lock()
	defer l.mu.Unlock()
	return len(l.waiters)
}
