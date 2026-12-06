// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package zbridge

import (
	"sync"
	"time"
)

// RecentWindow is how long a sender stays a legitimate message destination (delivery and retry receipts follow the decrypted
// envelope within seconds; the window also covers a slow redelivery).
const RecentWindow = 10 * time.Minute

// RecentMaxEntries bounds the set; when it is full the entry seen longest ago is evicted.
const RecentMaxEntries = 1024

// Recent is the set of recent senders behind the tripwire's message rule. Add runs on the bridge's seen callback and Has inside
// the ws callback, on different library goroutines, so both lock.
type Recent struct {
	mu   sync.Mutex
	now  func() time.Time
	seen map[string]time.Time
}

// NewRecent returns an empty set. Parameters: now is the clock (time.Now outside tests).
func NewRecent(now func() time.Time) *Recent {
	return &Recent{now: now, seen: make(map[string]time.Time)}
}

// Add remembers id (normalised; an invalid id is ignored) as seen now; a known id gets a fresh window, no second entry.
func (r *Recent) Add(id string) {
	n := normaliseServiceID(id)
	if n == "" {
		return
	}
	r.mu.Lock()
	defer r.mu.Unlock()
	if _, known := r.seen[n]; !known && len(r.seen) >= RecentMaxEntries {
		r.evictOldest()
	}
	r.seen[n] = r.now()
}

// Has reports whether id (normalised) was added less than RecentWindow ago.
func (r *Recent) Has(id string) bool {
	n := normaliseServiceID(id)
	if n == "" {
		return false
	}
	r.mu.Lock()
	defer r.mu.Unlock()
	at, ok := r.seen[n]
	return ok && r.now().Sub(at) < RecentWindow
}

// Len returns the number of entries, expired ones included.
func (r *Recent) Len() int {
	r.mu.Lock()
	defer r.mu.Unlock()
	return len(r.seen)
}

func (r *Recent) evictOldest() {
	var oldest string
	var at time.Time
	for id, t := range r.seen {
		if oldest == "" || t.Before(at) {
			oldest, at = id, t
		}
	}
	delete(r.seen, oldest)
}
