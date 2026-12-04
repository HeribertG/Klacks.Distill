// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Delivery of one message at a time: the adapter blocks in Deliver until Distill acks, nacks or the 30 s deadline passes.

package session

import (
	"context"
	"time"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

type pending struct {
	seq        int64
	externalID string
	reply      chan bool
	deadline   <-chan time.Time
}

type deliverRequest struct {
	message contract.Message
	reply   chan bool
}

// deliver runs in the adapter's goroutine: one message at a time (window 1), served in the order the calls arrived, blocking
// until the engine answers. Once the message is written the window stays closed until the engine resolved it (ack, nack,
// deadline, shutdown), even when the caller's ctx ends first: the caller returns false at once, the window opens later.
func (s *Session) deliver(ctx context.Context, m contract.Message) bool {
	if !s.gate.Acquire(ctx, s.done) {
		return false
	}
	reply := make(chan bool, 1)
	select {
	case s.inbox <- deliverRequest{message: m, reply: reply}:
	case <-s.done:
		s.gate.Release()
		return false
	}
	select {
	case ok := <-reply:
		s.gate.Release()
		return ok
	case <-s.done:
		s.gate.Release()
		return false
	case <-ctx.Done():
		go func() {
			select {
			case <-reply:
			case <-s.done:
			}
			s.gate.Release()
		}()
		return false
	}
}

func (s *Session) onDeliver(r deliverRequest) {
	if s.pending != nil {
		s.log.WarnCode(logsink.CodeProtocolError)
		r.reply <- false
		return
	}
	m := r.message
	if m.Flags.Disappearing || m.Flags.ViewOnce || m.Flags.Restricted || !s.preview {
		m.PreviewSource = ""
	}
	m.T = contract.TypeMessage
	m.Seq = s.seq + 1
	if contract.ValidateMessage(m) != nil {
		s.log.WarnCode(logsink.CodeProtocolError)
		r.reply <- true
		return
	}
	if s.write(m) != nil {
		r.reply <- false
		return
	}
	s.seq = m.Seq
	s.pending = &pending{seq: m.Seq, externalID: m.ExternalID, reply: r.reply, deadline: s.cfg.After(AckDeadline)}
}

func (s *Session) resolve(cmd contract.Command) {
	if s.pending == nil || s.pending.seq != cmd.Seq {
		s.log.WarnCode(logsink.CodeProtocolError)
		return
	}
	ok := cmd.T == contract.CmdAck
	if ok {
		s.acked.add(s.pending.externalID)
		if s.drain != nil {
			s.drain.delivered()
		}
	} else {
		s.log.WarnCode(logsink.CodeNackReceived)
	}
	s.pending.reply <- ok
	s.pending = nil
}

func (s *Session) onAckDeadline() {
	if s.pending == nil {
		return
	}
	s.log.WarnCode(logsink.CodeAckTimeout)
	s.pending.reply <- false
	s.pending = nil
}

func (s *Session) failPending() {
	if s.pending != nil {
		s.pending.reply <- false
		s.pending = nil
	}
}

// idRing remembers the last n acknowledged external ids (P10).
type idRing struct {
	order []string
	set   map[string]bool
	next  int
}

func newIDRing(n int) *idRing { return &idRing{order: make([]string, n), set: map[string]bool{}} }

func (r *idRing) add(id string) {
	if r.set[id] {
		return
	}
	if old := r.order[r.next]; old != "" {
		delete(r.set, old)
	}
	r.order[r.next] = id
	r.set[id] = true
	r.next = (r.next + 1) % len(r.order)
}

func (r *idRing) has(id string) bool { return r.set[id] }

// rateWindow counts events per minute.
type rateWindow struct {
	start time.Time
	count int
}

func (w *rateWindow) allow(now time.Time, limit int) bool {
	if now.Sub(w.start) >= time.Minute {
		w.start, w.count = now, 0
	}
	if w.count >= limit {
		return false
	}
	w.count++
	return true
}
