// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// The serial adapter worker: Connect and Disconnect run one at a time in the order Distill's commands arrived.

package session

// enqueue hands a connection operation to the one adapter worker, so Connect and Disconnect run in the order Distill
// sent them (a Disconnect at the end of a drain can never overtake the next Connect, I3). Link runs on its own goroutine
// because it lasts up to 160 s and CancelLink must reach it at once.
func (s *Session) enqueue(op func()) {
	select {
	case s.ops <- op:
	case <-s.done:
	}
}

func (s *Session) runOps() {
	for {
		select {
		case op := <-s.ops:
			op()
		case <-s.done:
			return
		}
	}
}
