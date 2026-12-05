// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package membuffer keeps the library's decrypted-event buffer in memory only (design D16 P1): a pending entry holds the
// plaintext until the handler succeeded, a processed entry only the hash, so a redelivery within this process is replayed or
// dropped as the library expects. Nothing reaches the disk; after a restart the buffer is empty (loss window L5).
// The package imports no library and no cgo package, so its tests also run with CGO_ENABLED=0.
// Parameters: max is the entry bound, now the clock.
package membuffer

import (
	"sync"
	"time"
)

// MaxEntries bounds the buffer; a Signal account rarely has more than a few envelopes in flight (window of one).
const MaxEntries = 4096

// Event is one buffered event. Plaintext nil means processed: the library read "no plaintext" as "already handled".
type Event struct {
	Plaintext       []byte
	ServerTimestamp uint64
	Inserted        time.Time
}

// Buffer is a bounded in-memory event buffer, safe for concurrent use.
type Buffer struct {
	mu      sync.Mutex
	max     int
	now     func() time.Time
	entries map[[32]byte]*Event
	order   [][32]byte
}

// New returns an empty buffer that holds at most max entries and stamps entries with now (time.Now when nil).
func New(max int, now func() time.Time) *Buffer {
	if now == nil {
		now = time.Now
	}
	return &Buffer{max: max, now: now, entries: map[[32]byte]*Event{}}
}

// Get returns a copy of the event and whether the hash is known. A known event with a nil Plaintext is processed.
func (b *Buffer) Get(hash [32]byte) (Event, bool) {
	b.mu.Lock()
	defer b.mu.Unlock()
	e, ok := b.entries[hash]
	if !ok {
		return Event{}, false
	}
	out := *e
	if e.Plaintext != nil {
		out.Plaintext = copyOf(e.Plaintext)
	}
	return out, true
}

// Put stores a pending event with a copy of the plaintext; an empty or nil plaintext stays pending (non-nil), never reads as
// processed. A hash that is already known is overwritten and keeps its place in the age order.
func (b *Buffer) Put(hash [32]byte, plaintext []byte, serverTimestamp uint64) {
	b.mu.Lock()
	defer b.mu.Unlock()
	if _, ok := b.entries[hash]; !ok {
		b.order = append(b.order, hash)
	}
	b.entries[hash] = &Event{Plaintext: copyOf(plaintext), ServerTimestamp: serverTimestamp, Inserted: b.now()}
	b.evict()
}

// Clear marks the event processed and forgets its plaintext; an unknown hash is ignored.
func (b *Buffer) Clear(hash [32]byte) {
	b.mu.Lock()
	defer b.mu.Unlock()
	if e, ok := b.entries[hash]; ok {
		e.Plaintext = nil
	}
}

// DeleteOlderThan forgets processed events inserted before t; pending events stay, as in the library's SQL buffer.
func (b *Buffer) DeleteOlderThan(t time.Time) {
	b.mu.Lock()
	defer b.mu.Unlock()
	kept := b.order[:0]
	for _, h := range b.order {
		if e := b.entries[h]; e.Plaintext == nil && e.Inserted.Before(t) {
			delete(b.entries, h)
			continue
		}
		kept = append(kept, h)
	}
	b.order = kept
}

// Len returns the number of buffered events (pending and processed).
func (b *Buffer) Len() int {
	b.mu.Lock()
	defer b.mu.Unlock()
	return len(b.entries)
}

func (b *Buffer) evict() {
	for len(b.order) > b.max {
		victim := 0
		for i, h := range b.order {
			if b.entries[h].Plaintext == nil {
				victim = i
				break
			}
		}
		delete(b.entries, b.order[victim])
		b.order = append(b.order[:victim], b.order[victim+1:]...)
	}
}

func copyOf(p []byte) []byte {
	return append(make([]byte, 0, len(p)), p...)
}
