// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"go.mau.fi/mautrix-signal/pkg/signalmeow/events"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/mapper"
)

// handle is the library's event handler; its result is the ack decision (F5). True for everything the helper does not deliver,
// a DecryptionError included: false there would block the queue for good (E3). A panic is contained and answered with true, so
// a deterministic panic cannot loop forever (P9).
func (a *Adapter) handle(evt events.SignalEvent) (result bool) {
	defer func() {
		if recover() != nil {
			a.log.WarnCode(logsink.CodeProtocolError)
			result = true
		}
	}()
	a.events.Traffic(a.now())
	switch e := evt.(type) {
	case *events.ChatEvent:
		return a.ordered(func() bool { return a.onChat(e) })
	case *events.QueueEmpty:
		a.events.QueueComplete()
	case *events.LoggedOut:
		a.events.Terminal(contract.StateLoggedOut, a.now())
	case *events.PrimaryDeviceSeen:
		a.events.State(contract.StateConnected)
	}
	return true
}

// ordered serves chat events one at a time in the order they reached the handler, and not at all after the adapter was closed.
func (a *Adapter) ordered(work func() bool) bool {
	if !a.msgs.Acquire(a.ctx, nil) {
		return false
	}
	defer a.msgs.Release()
	return work()
}

// onChat forwards a remote deletion, then decides delivery without names first, so a message that is never delivered costs no
// lookup. A blocked sender's group message is acked without delivery (the library drops only blocked direct messages); when the
// local row cannot be read the check fails open and a storeError code is written. Distill's
// nack keeps the envelope at the server; the restart in redeliverLater brings it back.
func (a *Adapter) onChat(e *events.ChatEvent) bool {
	now := a.now()
	v, ok := extract(e, a.ownACI(), now)
	if !ok {
		return true
	}
	if r, ok := mapper.Revoke(v, a.idKey); ok {
		a.events.Revoked(r.ExternalID, r.Direct)
		return true
	}
	if _, deliver := mapper.Decide(v, a.idKey, now); !deliver {
		return true
	}
	r, err := a.names.local(a.ctx, e.Info.Sender)
	if err != nil {
		a.log.WarnCode(logsink.CodeStoreError)
	}
	if r != nil && r.Blocked {
		return true
	}
	a.names.fill(a.ctx, &v, e.Info.Sender, r)
	m, deliver := mapper.Decide(v, a.idKey, now)
	if !deliver {
		return true
	}
	if a.events.Deliver(a.ctx, m) {
		return true
	}
	a.redeliverLater()
	return false
}
