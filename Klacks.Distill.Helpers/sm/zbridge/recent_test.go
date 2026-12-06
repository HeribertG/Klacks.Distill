// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package zbridge

import (
	"fmt"
	"sync"
	"testing"
	"time"
)

type fakeClock struct {
	mu  sync.Mutex
	now time.Time
}

func (c *fakeClock) Now() time.Time {
	c.mu.Lock()
	defer c.mu.Unlock()
	return c.now
}

func (c *fakeClock) advance(d time.Duration) {
	c.mu.Lock()
	defer c.mu.Unlock()
	c.now = c.now.Add(d)
}

func newClock() *fakeClock { return &fakeClock{now: time.Unix(1700000000, 0)} }

func uuidOf(i int) string { return fmt.Sprintf("00000000-0000-0000-0000-%012d", i) }

func TestRecentAddAndHasNormalise(t *testing.T) {
	r := NewRecent(newClock().Now)
	r.Add(peerUpper)
	if !r.Has(peerACI) || !r.Has("ACI:"+peerUpper) {
		t.Fatal("a normalised id must be found in every accepted form")
	}
	if r.Has("PNI:" + peerACI) {
		t.Fatal("a PNI must not match an ACI")
	}
	if r.Has(strangerACI) {
		t.Fatal("an id never added must not be found")
	}
}

func TestRecentIgnoresInvalidIDs(t *testing.T) {
	r := NewRecent(newClock().Now)
	r.Add("")
	r.Add("not-a-uuid")
	if r.Len() != 0 {
		t.Fatalf("Len = %d, want 0", r.Len())
	}
	if r.Has("") {
		t.Fatal("the empty id must never be found")
	}
}

func TestRecentExpires(t *testing.T) {
	clock := newClock()
	r := NewRecent(clock.Now)
	r.Add(peerACI)
	clock.advance(RecentWindow - time.Second)
	if !r.Has(peerACI) {
		t.Fatal("an id inside the window must be found")
	}
	clock.advance(time.Second)
	if r.Has(peerACI) {
		t.Fatal("an id at the end of the window must be expired")
	}
}

func TestRecentReAddRefreshes(t *testing.T) {
	clock := newClock()
	r := NewRecent(clock.Now)
	r.Add(peerACI)
	clock.advance(RecentWindow - time.Second)
	r.Add(peerACI)
	clock.advance(RecentWindow - time.Second)
	if !r.Has(peerACI) {
		t.Fatal("a re-added id must have a fresh window")
	}
	if r.Len() != 1 {
		t.Fatalf("Len = %d, want 1 (no duplicate entry)", r.Len())
	}
}

func TestRecentBoundEvictsTheOldest(t *testing.T) {
	clock := newClock()
	r := NewRecent(clock.Now)
	for i := 0; i < RecentMaxEntries; i++ {
		r.Add(uuidOf(i))
		clock.advance(time.Millisecond)
	}
	r.Add(uuidOf(0))
	r.Add(uuidOf(RecentMaxEntries))
	if r.Len() != RecentMaxEntries {
		t.Fatalf("Len = %d, want %d", r.Len(), RecentMaxEntries)
	}
	if !r.Has(uuidOf(0)) {
		t.Fatal("a refreshed id must not be evicted")
	}
	if r.Has(uuidOf(1)) {
		t.Fatal("the oldest id must be evicted")
	}
	if !r.Has(uuidOf(RecentMaxEntries)) || !r.Has(uuidOf(2)) {
		t.Fatal("newer ids must stay")
	}
}

func TestRecentIsSafeForConcurrentUse(t *testing.T) {
	r := NewRecent(newClock().Now)
	var wg sync.WaitGroup
	const workers = 8
	const perWorker = 200
	for w := 0; w < workers; w++ {
		wg.Add(1)
		go func(w int) {
			defer wg.Done()
			for i := 0; i < perWorker; i++ {
				id := uuidOf(w*perWorker + i)
				r.Add(id)
				r.Has(id)
			}
		}(w)
	}
	wg.Wait()
	if r.Len() != RecentMaxEntries {
		t.Fatalf("Len = %d, want %d", r.Len(), RecentMaxEntries)
	}
}
