// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// The Events implementation handed to the adapter: every method posts to the engine's inbox, the engine writes the lines.

package session

import (
	"context"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

type (
	revokedEvent struct {
		externalID string
		direct     bool
	}
	stateEvent    struct{ state string }
	terminalEvent struct {
		state string
		until time.Time
	}
	linkStepEvent struct {
		display, data string
		expires       time.Time
	}
	linkedEvent     struct{ self contract.Self }
	linkFailedEvent struct{ reason string }
	queueComplete   struct{}
	trafficEvent    struct{ at time.Time }
)

type eventSink struct{ s *Session }

func (e eventSink) Deliver(ctx context.Context, m contract.Message) bool { return e.s.deliver(ctx, m) }
func (e eventSink) Revoked(id string, direct bool)                       { e.s.postEvent(revokedEvent{id, direct}) }
func (e eventSink) State(state string)                                   { e.s.postEvent(stateEvent{state}) }
func (e eventSink) Terminal(state string, until time.Time) {
	e.s.postEvent(terminalEvent{state, until})
}
func (e eventSink) LinkStep(display, data string, expires time.Time) {
	e.s.postEvent(linkStepEvent{display, data, expires})
}
func (e eventSink) Linked(self contract.Self) { e.s.postEvent(linkedEvent{self}) }
func (e eventSink) LinkFailed(reason string)  { e.s.postEvent(linkFailedEvent{reason}) }
func (e eventSink) QueueComplete()            { e.s.postEvent(queueComplete{}) }
func (e eventSink) Traffic(at time.Time)      { e.s.postEvent(trafficEvent{at}) }

func (s *Session) postEvent(v any) {
	select {
	case s.inbox <- v:
	case <-s.done:
	}
}

func (s *Session) endLink() {
	if s.cancelLink != nil {
		s.cancelLink()
		s.cancelLink = nil
	}
}

// onLinkFailed reports a link that did not end in a linked device. A business account is the one failure that also ends the
// helper: its device was already removed from the store (Logout deletes it, and a failed Logout is followed by the local
// delete), the library client is unusable afterwards, so Distill starts a fresh helper process for the next attempt.
func (s *Session) onLinkFailed(reason string) (int, bool) {
	s.endLink()
	s.log.WarnCode(logsink.CodeLinkFailed)
	s.state = contract.StateNotLinked
	_ = s.write(contract.LinkFailedLine(reason))
	if reason != contract.LinkBusinessAccount {
		return 0, false
	}
	s.failPending()
	s.drain = nil
	_ = s.write(contract.ByeLine())
	return ExitOK, true
}

func (s *Session) onEvent(_ context.Context, e any) (int, bool) {
	switch v := e.(type) {
	case deliverRequest:
		s.onDeliver(v)
	case trafficEvent:
		s.lastTraffic = v.at
	case revokedEvent:
		if (v.direct || s.acked.has(v.externalID)) && contract.ValidExternalID(v.externalID) {
			if s.revokes.allow(s.cfg.Now(), RevokedPerMinute) {
				_ = s.write(contract.RevokedLine(v.externalID))
			} else {
				s.log.WarnCode(logsink.CodeProtocolError)
			}
		}
	case stateEvent:
		s.onState(v.state)
	case terminalEvent:
		return s.onTerminal(v)
	case linkStepEvent:
		_ = s.write(contract.LinkStepLine(v.display, v.data, contract.FormatUTC(v.expires)))
	case linkedEvent:
		s.endLink()
		self := v.self
		s.self, s.selfOnNext = &self, true
		_ = s.write(contract.LinkedLine(self))
	case linkFailedEvent:
		return s.onLinkFailed(v.reason)
	case queueComplete:
		if s.drain != nil {
			s.drain.complete(s.cfg.After)
		}
	}
	return 0, false
}
