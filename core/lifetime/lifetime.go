// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package lifetime binds the helper to Distill (contract section 1): its own process group and umask 077 on Linux, and a
// parent check at least every 5 seconds. It never uses PR_SET_PDEATHSIG and starts no child process.
package lifetime

import (
	"os"
	"time"
)

const ParentCheckInterval = 2 * time.Second

// ParentPID is the getppid() the watch compares.
func ParentPID() int { return os.Getppid() }

// Watch calls gone once when getppid() returns another value than at the start; stop ends the watch.
func Watch(getppid func() int, every time.Duration, gone func()) (stop func()) {
	first := getppid()
	done := make(chan struct{})
	go func() {
		ticker := time.NewTicker(every)
		defer ticker.Stop()
		for {
			select {
			case <-done:
				return
			case <-ticker.C:
				if getppid() != first {
					gone()
					return
				}
			}
		}
	}()
	return func() { close(done) }
}
