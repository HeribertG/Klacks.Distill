// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"

	"go.mau.fi/whatsmeow/types/events"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/wa/mapper"
)

// handle is the library's event handler; its result is the ack decision for messages (SynchronousAck, D16). The library calls
// it from several goroutines at once (H4), so everything that ends up at Distill goes through one ordered lock. A panic is
// contained and answered with true: the library would otherwise acknowledge the message as handled anyway (it recovers
// handler panics and reports success), and false would make a deterministic panic loop forever (P9).
func (a *Adapter) handle(evt any) (result bool) {
	defer func() {
		if recover() != nil {
			a.log.WarnCode(logsink.CodeProtocolError)
			result = true
		}
	}()
	if _, gone := evt.(*events.Disconnected); !gone {
		a.events.Traffic(a.now())
	}
	switch e := evt.(type) {
	case *events.Message:
		return a.ordered(func() bool { return a.onMessage(e) })
	case *events.UndecryptableMessage:
		return a.ordered(func() bool { return a.onUndecryptable(e) })
	case *events.OfflineSyncCompleted:
		a.events.QueueComplete()
	case *events.Connected:
		a.onConnected()
	case *events.Disconnected:
		a.reportDrop(contract.StateIdle)
	case *events.LoggedOut:
		a.events.Terminal(contract.StateLoggedOut, a.now())
	case *events.StreamReplaced:
		a.events.Terminal(contract.StateKeysInUse, a.now())
	case *events.ClientOutdated:
		a.events.Terminal(contract.StateOutdated, a.now())
	case *events.TemporaryBan:
		a.events.Terminal(contract.StateTempBanned, a.now().Add(e.Expire))
	case *events.PairSuccess:
		a.onPairSuccess(e)
	case events.PermanentDisconnect:
		a.reportDrop(contract.StateUnreachable)
	}
	return true
}

// reportDrop turns a lost connection into a state. During a link the QR channel reports the same event as the end of the
// link, so the drop is only remembered (it turns "codes ran out" into "network refused"); a device that is not linked has no
// idle or unreachable state in the contract.
func (a *Adapter) reportDrop(state string) {
	a.mu.Lock()
	linking := a.linking
	if linking {
		a.linkDropped = true
	}
	a.mu.Unlock()
	if linking || a.own().PN.IsEmpty() {
		return
	}
	a.events.State(state)
}

// ordered serves message events one at a time in the order they reached the handler, and not at all while a business account
// is being removed or after the adapter was closed.
func (a *Adapter) ordered(work func() bool) bool {
	if !a.msgs.Acquire(a.ctx, nil) {
		return false
	}
	defer a.msgs.Release()
	if a.businessPending() {
		return false
	}
	return work()
}

func (a *Adapter) onMessage(e *events.Message) bool {
	v := Extract(e, a.own(), a.dir.Canonical)
	d := mapper.Decide(v, a.idKey)
	if d.Deliver {
		v.ContactName, v.BusinessName = a.dir.ContactName(a.ctx, e.Info.Sender)
		if e.Info.IsGroup {
			v.GroupLabel = a.dir.GroupName(a.ctx, e.Info.Chat)
		}
		d = mapper.Decide(v, a.idKey)
	}
	if d.RevokeExternalID != "" {
		a.events.Revoked(d.RevokeExternalID, d.RevokeDirect)
	}
	if !d.Deliver {
		return true
	}
	return a.events.Deliver(a.ctx, d.Message)
}

func (a *Adapter) onUndecryptable(e *events.UndecryptableMessage) bool {
	if e.UnavailableType != events.UnavailableTypeViewOnce || e.Info.IsGroup || e.Info.IsFromMe {
		return true
	}
	v := mapper.View{
		ChatCanonical: a.dir.Canonical(e.Info.Chat), ChatServer: e.Info.Chat.Server,
		SenderCanonical: a.dir.Canonical(e.Info.Sender), MessageID: string(e.Info.ID),
		Sent: e.Info.Timestamp, Received: a.now(), Kind: contract.KindOther, ViewOnce: true, PushName: e.Info.PushName,
	}
	v.ContactName, v.BusinessName = a.dir.ContactName(a.ctx, e.Info.Sender)
	d := mapper.Decide(v, a.idKey)
	if !d.Deliver {
		return true
	}
	return a.events.Deliver(a.ctx, d.Message)
}

// onPairSuccess reports the link. A business account is not linked: it is logged out again once the connection that follows the
// pairing is up (the library restarts the stream after pairing, and a logout needs a logged-in connection, I4); a timer covers
// the case that this connection never comes.
func (a *Adapter) onPairSuccess(e *events.PairSuccess) {
	if e.BusinessName == "" {
		a.events.Linked(a.makeSelf(e.ID, e.LID, ownName(a.cli)))
		return
	}
	a.mu.Lock()
	a.business = businessWaiting
	a.mu.Unlock()
	go func() {
		select {
		case <-a.after(businessGrace):
			if a.takeBusiness() {
				a.removeBusinessAccount()
			}
		case <-a.ctx.Done():
		}
	}()
}

func (a *Adapter) onConnected() {
	if a.takeBusiness() {
		go a.removeBusinessAccount()
		return
	}
	a.events.State(contract.StateConnected)
}

// removeBusinessAccount ends with the device gone from the store: the logout deletes it, and when the logout did not get through
// (no logged-in connection within the 10 s, or the adapter was closed) it is deleted locally, so that the next start does not
// treat a business account as linked. The local delete finishes before the link is reported failed: the session ends the helper
// on that report. The state stays "removing", so no message of the account is acknowledged afterwards.
func (a *Adapter) removeBusinessAccount() {
	ctx, cancel := context.WithTimeout(a.ctx, unlinkWait)
	defer cancel()
	if !a.unlink(ctx) {
		a.cli.Disconnect()
		a.forgetLocally()
	}
	a.events.LinkFailed(contract.LinkBusinessAccount)
}

func (a *Adapter) forgetLocally() {
	ctx, cancel := context.WithTimeout(context.Background(), forgetWait)
	defer cancel()
	a.removal.Lock()
	defer a.removal.Unlock()
	if a.forget(ctx) != nil {
		a.log.WarnCode(logsink.CodeStoreError)
	}
}

func (a *Adapter) businessPending() bool {
	a.mu.Lock()
	defer a.mu.Unlock()
	return a.business != businessNone
}

// takeBusiness moves a business account that waits for its reconnect to "being removed" and tells the caller to do the removal.
func (a *Adapter) takeBusiness() bool {
	a.mu.Lock()
	defer a.mu.Unlock()
	if a.business != businessWaiting {
		return false
	}
	a.business = businessRemoving
	return true
}
