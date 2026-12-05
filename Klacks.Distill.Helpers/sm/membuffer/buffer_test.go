// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package membuffer

import (
	"bytes"
	"crypto/sha256"
	"strconv"
	"sync"
	"testing"
	"time"
)

var epoch = time.Date(2026, 12, 5, 12, 0, 0, 0, time.UTC)

type fakeClock struct {
	mu  sync.Mutex
	now time.Time
}

func (c *fakeClock) Now() time.Time {
	c.mu.Lock()
	defer c.mu.Unlock()
	return c.now
}

func (c *fakeClock) Advance(d time.Duration) {
	c.mu.Lock()
	defer c.mu.Unlock()
	c.now = c.now.Add(d)
}

func hashOf(i int) [32]byte {
	return sha256.Sum256([]byte(strconv.Itoa(i)))
}

func newTestBuffer(max int) (*Buffer, *fakeClock) {
	clock := &fakeClock{now: epoch}
	return New(max, clock.Now), clock
}

func TestPutThenGetReturnsThePlaintext(t *testing.T) {
	b, _ := newTestBuffer(MaxEntries)
	h := hashOf(1)
	b.Put(h, []byte("hello"), 42)

	got, ok := b.Get(h)
	if !ok {
		t.Fatal("a put hash is unknown")
	}
	if !bytes.Equal(got.Plaintext, []byte("hello")) || got.ServerTimestamp != 42 || !got.Inserted.Equal(epoch) {
		t.Fatalf("got %+v", got)
	}
}

func TestClearMarksTheEventProcessedAndDropsThePlaintext(t *testing.T) {
	b, _ := newTestBuffer(MaxEntries)
	h := hashOf(1)
	b.Put(h, []byte("hello"), 42)
	b.Clear(h)

	got, ok := b.Get(h)
	if !ok {
		t.Fatal("a processed hash must stay known")
	}
	if got.Plaintext != nil {
		t.Fatalf("processed event keeps plaintext %q", got.Plaintext)
	}
	if got.ServerTimestamp != 42 {
		t.Fatalf("server timestamp %d, want 42", got.ServerTimestamp)
	}
}

func TestClearOfAnUnknownHashDoesNothing(t *testing.T) {
	b, _ := newTestBuffer(MaxEntries)
	b.Clear(hashOf(9))
	if _, ok := b.Get(hashOf(9)); ok {
		t.Fatal("Clear must not create an entry")
	}
}

func TestAnUnknownHashIsNotFound(t *testing.T) {
	b, _ := newTestBuffer(MaxEntries)
	if _, ok := b.Get(hashOf(1)); ok {
		t.Fatal("a never put hash is known")
	}
}

func TestAnEmptyPlaintextIsPendingNotProcessed(t *testing.T) {
	b, _ := newTestBuffer(MaxEntries)
	h := hashOf(1)
	b.Put(h, []byte{}, 1)
	got, ok := b.Get(h)
	if !ok || got.Plaintext == nil {
		t.Fatalf("an empty plaintext must stay pending, got %+v ok=%v", got, ok)
	}
	b.Put(hashOf(2), nil, 1)
	got, _ = b.Get(hashOf(2))
	if got.Plaintext == nil {
		t.Fatal("a nil plaintext put must not read as processed")
	}
}

func TestDeleteOlderThanRemovesOnlyProcessedEntriesBeforeTheCutoff(t *testing.T) {
	b, clock := newTestBuffer(MaxEntries)
	oldProcessed, oldPending, newProcessed := hashOf(1), hashOf(2), hashOf(3)

	b.Put(oldProcessed, []byte("a"), 1)
	b.Put(oldPending, []byte("b"), 2)
	b.Clear(oldProcessed)
	clock.Advance(time.Hour)
	cutoff := clock.Now()
	b.Put(newProcessed, []byte("c"), 3)
	b.Clear(newProcessed)

	b.DeleteOlderThan(cutoff)

	if _, ok := b.Get(oldProcessed); ok {
		t.Error("old processed entry survived")
	}
	if _, ok := b.Get(oldPending); !ok {
		t.Error("old pending entry was removed")
	}
	if _, ok := b.Get(newProcessed); !ok {
		t.Error("new processed entry was removed")
	}
	if n := b.Len(); n != 2 {
		t.Errorf("Len = %d, want 2", n)
	}
}

func TestOverflowEvictsTheOldestProcessedEntryFirst(t *testing.T) {
	const bound = 3
	b, _ := newTestBuffer(bound)
	for i := 1; i <= bound; i++ {
		b.Put(hashOf(i), []byte("p"), uint64(i))
	}
	b.Clear(hashOf(2))
	b.Clear(hashOf(3))

	b.Put(hashOf(4), []byte("p"), 4)

	if _, ok := b.Get(hashOf(2)); ok {
		t.Error("the oldest processed entry (2) was not evicted")
	}
	for _, i := range []int{1, 3, 4} {
		if _, ok := b.Get(hashOf(i)); !ok {
			t.Errorf("entry %d was evicted", i)
		}
	}
	if n := b.Len(); n != bound {
		t.Errorf("Len = %d, want %d", n, bound)
	}
}

func TestOverflowWithoutAProcessedEntryEvictsTheOldestPending(t *testing.T) {
	const bound = 3
	b, _ := newTestBuffer(bound)
	for i := 1; i <= bound+1; i++ {
		b.Put(hashOf(i), []byte("p"), uint64(i))
	}

	if _, ok := b.Get(hashOf(1)); ok {
		t.Error("the oldest pending entry was not evicted")
	}
	for _, i := range []int{2, 3, 4} {
		if _, ok := b.Get(hashOf(i)); !ok {
			t.Errorf("entry %d was evicted", i)
		}
	}
	if n := b.Len(); n != bound {
		t.Errorf("Len = %d, want %d", n, bound)
	}
}

func TestPutOfAKnownHashDoesNotGrowTheBuffer(t *testing.T) {
	const bound = 3
	b, _ := newTestBuffer(bound)
	for i := 0; i < 10; i++ {
		b.Put(hashOf(1), []byte("again"), 1)
	}
	if n := b.Len(); n != 1 {
		t.Fatalf("Len = %d, want 1", n)
	}
}

func TestThePlaintextIsCopiedOnPutAndOnGet(t *testing.T) {
	b, _ := newTestBuffer(MaxEntries)
	h := hashOf(1)
	source := []byte("secret")
	b.Put(h, source, 1)
	source[0] = 'X'

	got, _ := b.Get(h)
	if string(got.Plaintext) != "secret" {
		t.Fatalf("buffer shares the caller's slice: %q", got.Plaintext)
	}
	got.Plaintext[0] = 'Y'
	again, _ := b.Get(h)
	if string(again.Plaintext) != "secret" {
		t.Fatalf("Get hands out the buffer's own slice: %q", again.Plaintext)
	}
}

func TestConcurrentUseIsRaceFree(t *testing.T) {
	const (
		workers   = 8
		perWorker = 500
		bound     = 64
	)
	b, clock := newTestBuffer(bound)
	var wg sync.WaitGroup
	for w := 0; w < workers; w++ {
		wg.Add(1)
		go func(w int) {
			defer wg.Done()
			for i := 0; i < perWorker; i++ {
				h := hashOf(w*perWorker + i)
				b.Put(h, []byte("x"), uint64(i))
				b.Get(h)
				b.Clear(h)
				if i%50 == 0 {
					clock.Advance(time.Second)
					b.DeleteOlderThan(clock.Now())
				}
			}
		}(w)
	}
	wg.Wait()
	if n := b.Len(); n > bound {
		t.Fatalf("Len = %d exceeds the bound %d", n, bound)
	}
}
