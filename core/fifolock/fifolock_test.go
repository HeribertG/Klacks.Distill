// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package fifolock

import (
	"context"
	"sync"
	"testing"
	"time"
)

const (
	settle  = 2 * time.Second
	stress  = 500
	waiters = 8
)

func waitForWaiting(t *testing.T, l *Lock, n int) {
	t.Helper()
	deadline := time.Now().Add(settle)
	for l.Waiting() != n {
		if time.Now().After(deadline) {
			t.Fatalf("waiting = %d, want %d", l.Waiting(), n)
		}
		time.Sleep(time.Millisecond)
	}
}

func TestWaitersAreServedInTheOrderTheyArrived(t *testing.T) {
	var l Lock
	l.Lock()
	var mu sync.Mutex
	var order []int
	var wg sync.WaitGroup
	for i := 0; i < waiters; i++ {
		wg.Add(1)
		go func() {
			defer wg.Done()
			l.Lock()
			mu.Lock()
			order = append(order, i)
			mu.Unlock()
			l.Release()
		}()
		waitForWaiting(t, &l, i+1)
	}
	l.Release()
	wg.Wait()
	for i, got := range order {
		if got != i {
			t.Fatalf("order %v, want arrival order", order)
		}
	}
}

func TestOnlyOneHolderAtATime(t *testing.T) {
	var l Lock
	var inside, peak int
	var mu sync.Mutex
	var wg sync.WaitGroup
	for i := 0; i < waiters; i++ {
		wg.Add(1)
		go func() {
			defer wg.Done()
			l.Lock()
			mu.Lock()
			inside++
			peak = max(peak, inside)
			mu.Unlock()
			time.Sleep(time.Millisecond)
			mu.Lock()
			inside--
			mu.Unlock()
			l.Release()
		}()
	}
	wg.Wait()
	if peak != 1 {
		t.Fatalf("%d holders at once", peak)
	}
}

func TestACancelledWaiterLeavesTheQueue(t *testing.T) {
	var l Lock
	l.Lock()
	ctx, cancel := context.WithCancel(context.Background())
	result := make(chan bool, 1)
	go func() { result <- l.Acquire(ctx, nil) }()
	waitForWaiting(t, &l, 1)
	cancel()
	if <-result {
		t.Fatal("a cancelled waiter must not get the lock")
	}
	if l.Waiting() != 0 {
		t.Fatalf("the cancelled waiter is still queued: %d", l.Waiting())
	}
	l.Release()
	if !l.Acquire(context.Background(), nil) {
		t.Fatal("the lock must be free again")
	}
}

func TestADoneChannelCancelsTheWait(t *testing.T) {
	var l Lock
	l.Lock()
	done := make(chan struct{})
	result := make(chan bool, 1)
	go func() { result <- l.Acquire(context.Background(), done) }()
	waitForWaiting(t, &l, 1)
	close(done)
	if <-result {
		t.Fatal("a closed done channel must end the wait")
	}
}

func TestAWaiterGrantedWhileItLeavesHandsTheLockOn(t *testing.T) {
	var l Lock
	l.Lock()
	w := l.enqueue()
	l.Release()
	l.leave(w)
	probe, stop := context.WithTimeout(context.Background(), settle)
	defer stop()
	if !l.Acquire(probe, nil) {
		t.Fatal("the lock granted to a leaving waiter leaked")
	}
}

func TestACancellationRacingAGrantNeverLeaksTheLock(t *testing.T) {
	var l Lock
	for i := 0; i < stress; i++ {
		l.Lock()
		ctx, cancel := context.WithCancel(context.Background())
		got := make(chan bool, 1)
		go func() { got <- l.Acquire(ctx, nil) }()
		waitForWaiting(t, &l, 1)
		go cancel()
		l.Release()
		if <-got {
			l.Release()
		}
		probe, stop := context.WithTimeout(context.Background(), settle)
		if !l.Acquire(probe, nil) {
			t.Fatalf("round %d: the lock leaked", i)
		}
		stop()
		l.Release()
	}
}
