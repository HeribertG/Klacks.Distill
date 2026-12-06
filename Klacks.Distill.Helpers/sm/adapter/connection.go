// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// The stay connection: receive loops, their status, the outdated stop (E10) and the restart that brings a nacked envelope back.
package adapter

import (
	"context"
	"errors"
	"time"

	"github.com/rs/zerolog"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

// statusOutdated is the HTTP status the chat socket handshake answers to a client version the server no longer accepts.
const statusOutdated = 499

// Connect starts the receive loops. Already running: nothing is written, the session treats the queue as complete (R-I3).
func (a *Adapter) Connect(context.Context) {
	if a.client() == nil {
		return
	}
	a.conn.Lock()
	defer a.conn.Unlock()
	if !a.running {
		a.startLocked()
	}
}

// Disconnect stops the receive loops; a stop the adapter did itself reports idle, as the WhatsApp helper does.
func (a *Adapter) Disconnect() {
	a.conn.Lock()
	was := a.running
	a.stopLocked()
	a.conn.Unlock()
	if was {
		a.events.State(contract.StateIdle)
	}
}

// startLocked starts one generation of receive loops on the adapter's context, with the Trace bridge logger: the keepalive, the
// senders and the outgoing requests are Trace and Debug lines.
func (a *Adapter) startLocked() {
	ctx := a.bridge.Logger(zerolog.TraceLevel).WithContext(a.ctx)
	statuses, err := a.startLib(ctx)
	if err != nil {
		a.events.State(contract.StateUnreachable)
		return
	}
	a.running = true
	a.gen++
	go a.watch(statuses, a.gen)
}

func (a *Adapter) stopLocked() {
	if !a.running {
		return
	}
	a.running = false
	a.gen++
	a.connected.Store(false)
	a.stopLib()
}

// startClient builds a fresh client for every start: the library drops a status equal to the client's last one, so a reused
// client would never report "connected" again after a stop.
func (a *Adapter) startClient(ctx context.Context) (chan signalmeow.SignalConnectionStatus, error) {
	a.cliMu.Lock()
	cli := a.newClient(a.device)
	a.cli = cli
	a.cliMu.Unlock()
	return cli.StartReceiveLoops(ctx)
}

func (a *Adapter) stopClient() {
	if cli := a.client(); cli != nil {
		_ = cli.StopReceiveLoops()
	}
}

func (a *Adapter) clientPrimaryIdle() bool {
	cli := a.client()
	return cli != nil && cli.AuthedWS.PrimaryDeviceIdle()
}

func (a *Adapter) current(gen int) bool {
	a.conn.Lock()
	defer a.conn.Unlock()
	return a.running && a.gen == gen
}

// watch drains one generation's status channel until the library closes it; statuses of a stopped generation are dropped.
func (a *Adapter) watch(statuses chan signalmeow.SignalConnectionStatus, gen int) {
	for status := range statuses {
		if a.current(gen) {
			a.onStatus(status.Event, status.Err)
		}
	}
}

// onStatus maps the library's connection events to contract states. An idle primary is reported after "connected", because only
// that state marks the session as connected (a drain would otherwise wait for its window). The library retries a plain error by itself, but a 499 is
// final: it would hammer the server every 10-60 s. Limit: the library forwards only changes of event type (receiving.go:252), so
// a 499 right after another error is not seen here.
func (a *Adapter) onStatus(event signalmeow.SignalConnectionEvent, err error) {
	switch event {
	case signalmeow.SignalConnectionEventConnected:
		a.connected.Store(true)
		a.events.State(contract.StateConnected)
		if a.primaryIdle() {
			a.events.State(contract.StatePrimaryIdle)
		}
	case signalmeow.SignalConnectionEventDisconnected:
		a.connected.Store(false)
		a.events.State(contract.StateConnecting)
	case signalmeow.SignalConnectionEventLoggedOut:
		a.connected.Store(false)
		a.events.Terminal(contract.StateLoggedOut, a.now())
	case signalmeow.SignalConnectionEventError:
		a.connected.Store(false)
		if outdated(err) {
			a.events.Terminal(contract.StateOutdated, a.now())
			a.stopLoops()
			return
		}
		a.events.State(contract.StateConnecting)
	case signalmeow.SignalConnectionEventFatalError:
		a.events.State(contract.StateUnreachable)
		a.stopLoops()
	}
}

func outdated(err error) bool {
	var status web.HTTPStatusError
	return errors.As(err, &status) && status.StatusCode == statusOutdated
}

func (a *Adapter) stopLoops() {
	a.conn.Lock()
	a.stopLocked()
	a.conn.Unlock()
}

// redeliverLater brings a nacked envelope back: the server redelivers it only on a new connection and Distill does not reconnect
// after a nack (plan Step 5b), so the loops are restarted once, at most every redeliveryInterval. A nack inside the interval is
// folded into one restart at the earliest allowed time, so no envelope waits for a reconnect that never comes.
// It runs on the library's request goroutine, so the scheduling moves to its own goroutine: conn is held across StopReceiveLoops.
func (a *Adapter) redeliverLater() {
	if a.ctx.Err() != nil {
		return
	}
	go a.scheduleRestart()
}

func (a *Adapter) scheduleRestart() {
	a.conn.Lock()
	if a.restartPending || !a.running {
		a.conn.Unlock()
		return
	}
	a.restartPending = true
	var wait <-chan time.Time
	if !a.lastRestart.IsZero() {
		if d := a.lastRestart.Add(redeliveryInterval).Sub(a.now()); d > 0 {
			wait = a.after(d)
		}
	}
	a.conn.Unlock()
	if wait != nil {
		select {
		case <-wait:
		case <-a.ctx.Done():
			a.conn.Lock()
			a.restartPending = false
			a.conn.Unlock()
			return
		}
	}
	a.restart()
}

func (a *Adapter) restart() {
	a.conn.Lock()
	defer a.conn.Unlock()
	a.restartPending = false
	if !a.running || a.ctx.Err() != nil {
		return
	}
	a.stopLocked()
	a.startLocked()
	a.lastRestart = a.now()
}
