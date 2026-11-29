// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Temporary stand-ins for the delivery and connection code of the next two tasks.

package session

import (
	"context"
	"time"

	"github.com/HeribertG/Klacks.Distill.Helpers/core/contract"
)

type pending struct{ deadline <-chan time.Time }
type drainState struct{ quiet, max <-chan time.Time }
type idRing struct{}
type eventSink struct{ s *Session }

func newIDRing(int) *idRing                                        { return &idRing{} }
func (s *Session) connect(context.Context, contract.Command)       {}
func (s *Session) resolve(contract.Command)                        {}
func (s *Session) failPending()                                    {}
func (s *Session) onAckDeadline()                                  {}
func (s *Session) endDrain(bool)                                   {}
func (s *Session) onEvent(context.Context, any) (int, bool)        { return 0, false }
func (e eventSink) Deliver(context.Context, contract.Message) bool { return false }
func (e eventSink) Revoked(string, bool)                           {}
func (e eventSink) State(string)                                   {}
func (e eventSink) Terminal(string, time.Time)                     {}
func (e eventSink) LinkStep(string, string, time.Time)             {}
func (e eventSink) Linked(contract.Self)                           {}
func (e eventSink) LinkFailed(string)                              {}
func (e eventSink) QueueComplete()                                 {}
func (e eventSink) Traffic(time.Time)                              {}
