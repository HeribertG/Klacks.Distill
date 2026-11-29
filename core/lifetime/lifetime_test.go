// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package lifetime

import (
	"sync/atomic"
	"testing"
	"time"
)

const (
	initialParent   = 100
	reparentedTo    = 1
	watchEvery      = 10 * time.Millisecond
	maxContractWait = 5 * time.Second
)

func TestWatchFiresWhenTheParentChanges(t *testing.T) {
	var ppid atomic.Int64
	ppid.Store(initialParent)
	gone := make(chan struct{})
	stop := Watch(func() int { return int(ppid.Load()) }, watchEvery, func() { close(gone) })
	defer stop()
	ppid.Store(reparentedTo)
	select {
	case <-gone:
	case <-time.After(time.Second):
		t.Fatal("parent change not seen")
	}
}

func TestWatchStaysQuietWhileTheParentLives(t *testing.T) {
	var ppid atomic.Int64
	ppid.Store(initialParent)
	gone := make(chan struct{})
	stop := Watch(func() int { return int(ppid.Load()) }, watchEvery, func() { close(gone) })
	defer stop()
	select {
	case <-gone:
		t.Fatal("gone fired although the parent did not change")
	case <-time.After(10 * watchEvery):
	}
}

func TestWatchStopsAfterStop(t *testing.T) {
	var ppid atomic.Int64
	ppid.Store(initialParent)
	var fired atomic.Bool
	stop := Watch(func() int { return int(ppid.Load()) }, watchEvery, func() { fired.Store(true) })
	stop()
	ppid.Store(reparentedTo)
	time.Sleep(10 * watchEvery)
	if fired.Load() {
		t.Fatal("gone fired after stop")
	}
}

func TestTheIntervalIsAtMostFiveSeconds(t *testing.T) {
	if ParentCheckInterval > maxContractWait {
		t.Fatal("contract: at least every 5 seconds")
	}
}
