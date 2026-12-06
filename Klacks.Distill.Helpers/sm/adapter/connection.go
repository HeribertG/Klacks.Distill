// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// The stay connection: receive loops, their status, the outdated stop (E10) and the restart that brings a nacked envelope back or
// revives the connection after a fatal error.
package adapter

import (
	"context"
	"errors"
	"time"

	"github.com/rs/zerolog"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/netfilter"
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
	a.wanted.Store(true)
	if !a.running {
		a.startLocked()
	}
}

// Disconnect stops the receive loops; a stop the adapter did itself reports idle, as the WhatsApp helper does.
func (a *Adapter) Disconnect() {
	a.conn.Lock()
	a.wanted.Store(false)
	was := a.running
	a.stopLocked()
	a.conn.Unlock()
	if was {
		a.events.State(contract.StateIdle)
	}
}

// startLocked starts one generation of receive loops on the adapter's context, with the Trace bridge logger: the keepalive, the
// senders and the outgoing requests are Trace and Debug lines. A failed start is unreachable and is retried by the limiter.
func (a *Adapter) startLocked() {
	ctx := a.bridge.Logger(zerolog.TraceLevel).WithContext(a.ctx)
	a.seenAllow.Store(false)
	statuses, err := a.startLib(ctx)
	if err != nil {
		a.events.State(contract.StateUnreachable)
		a.requestRestart()
		return
	}
	gen := a.gen + 1
	if !a.spawn(func() { a.watch(statuses, gen) }) {
		a.stopLib()
		return
	}
	a.running = true
	a.gen = gen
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

// clientPrimaryIdle must be called with conn held: StopReceiveLoops, which clears AuthedWS, runs under conn too.
func (a *Adapter) clientPrimaryIdle() bool {
	cli := a.client()
	return cli != nil && cli.AuthedWS.PrimaryDeviceIdle()
}

// watch drains one generation's status channel until the library closes it; statuses of a stopped generation are dropped. The
// primary-idle flag is read in the same critical section that decides the generation is current; the first "connected" of a
// generation arms its liveness check.
func (a *Adapter) watch(statuses chan signalmeow.SignalConnectionStatus, gen int) {
	for status := range statuses {
		connected := status.Event == signalmeow.SignalConnectionEventConnected
		a.conn.Lock()
		current := a.running && a.gen == gen
		idle := current && connected && a.primaryIdle()
		arm := current && connected && a.liveArmed != gen
		rearmed := a.liveRearm == gen
		if arm {
			a.liveArmed = gen
		}
		a.conn.Unlock()
		if current {
			a.onStatus(status.Event, status.Err, idle)
		}
		if arm {
			a.spawn(func() { a.checkLiveness(gen, rearmed) })
		}
	}
}

// checkLiveness ends the helper when the tripwire saw no allowed request within a.liveness after the generation's first
// "connected": the library sends the capabilities PUT once per StartReceiveLoops (receiving.go:265-273), so silence means the
// bridge no longer reads the library's request lines and the tripwire is blind (fail closed). The PUT may be logged before the
// status arrives; seenAllow is reset in startLocked, so it counts for this generation. A stopped generation or a closed adapter
// ends the check. Not connected when the wait ends: the PUT waits in the library's send channel for the next connection, so the
// check is disarmed and the next "connected" of the same generation arms it again (rearmed). A re-armed window that passes
// without an allowed request restarts the loops instead of tripping: the PUT can be lost in the reconnect, its retries are
// dropped as too old before they are logged (web/signalwebsocket.go:580-583,684-697), and a fresh client sends it again under a
// first window of its own.
func (a *Adapter) checkLiveness(gen int, rearmed bool) {
	select {
	case <-a.after(a.liveness):
	case <-a.ctx.Done():
		return
	}
	a.conn.Lock()
	current := a.running && a.gen == gen
	if current && !a.seenAllow.Load() && !a.connected.Load() {
		a.liveArmed = 0
		a.liveRearm = gen
		current = false
	}
	a.conn.Unlock()
	if !current || a.seenAllow.Load() {
		return
	}
	if rearmed {
		a.requestRestart()
		return
	}
	a.tripwire()
}

// onStatus maps the library's connection events to contract states. An idle primary is reported after "connected", because only
// that state marks the session as connected (a drain would otherwise wait for its window). The library retries a plain error by
// itself, but a 499 is final. After a fatal error the library stops retrying, and Distill reconnects only a connected helper, so
// the adapter restarts the loops itself through the limiter.
func (a *Adapter) onStatus(event signalmeow.SignalConnectionEvent, err error, primaryIdle bool) {
	switch event {
	case signalmeow.SignalConnectionEventConnected:
		a.connected.Store(true)
		a.events.State(contract.StateConnected)
		if primaryIdle {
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
			a.stopOutdated()
			return
		}
		a.events.State(contract.StateConnecting)
	case signalmeow.SignalConnectionEventFatalError:
		a.events.State(contract.StateUnreachable)
		a.stopLoops()
		a.requestRestart()
	}
}

func outdated(err error) bool {
	var status web.HTTPStatusError
	return errors.As(err, &status) && status.StatusCode == statusOutdated
}

// onHTTPStatus sees every answered request of the library's HTTP client (netfilter.Filter.OnStatus). The status channel forwards
// only changes of event type (receiving.go:252), so a 499 after another error never arrives there; the handshake answer does.
// It runs on the library's connect loop, which StopReceiveLoops waits for, so the stop runs on its own goroutine. While a link
// runs, a 499 on the provisioning socket or on the link-confirm socket (provisioning.go:423-426, the chat path) fails the link as
// outdated; no account is linked then, so there are no loops to stop.
func (a *Adapter) onHTTPStatus(path string, code int) {
	if code != statusOutdated {
		return
	}
	switch {
	case a.linking.Load():
		if path == netfilter.ChatSocketPath || path == netfilter.ProvisioningSocketPath {
			a.linkOutdated.Store(true)
		}
	case path == netfilter.ChatSocketPath:
		a.spawn(a.stopOutdated)
	}
}

// spawn runs work on a goroutine counted by workers, unless Close has begun: then the work is skipped and spawn reports false.
// The closing check and Add share workersMu, so no Add can race Close's Wait.
func (a *Adapter) spawn(work func()) bool {
	a.workersMu.Lock()
	defer a.workersMu.Unlock()
	if a.closing {
		return false
	}
	a.workers.Add(1)
	go func() {
		defer a.workers.Done()
		work()
	}()
	return true
}

// stopOutdated reports outdated once and stops the loops for good.
func (a *Adapter) stopOutdated() {
	a.wanted.Store(false)
	if !a.outdatedSeen.Swap(true) {
		a.events.Terminal(contract.StateOutdated, a.now())
	}
	a.stopLoops()
}

func (a *Adapter) stopLoops() {
	a.conn.Lock()
	a.stopLocked()
	a.conn.Unlock()
}

// redeliverLater brings a nacked envelope back: the server redelivers it only on a new connection and Distill does not reconnect
// after a nack (plan Step 5b).
func (a *Adapter) redeliverLater() {
	if a.ctx.Err() != nil {
		return
	}
	a.requestRestart()
}

// requestRestart schedules one restart with a fresh client, at most every redeliveryInterval. Requests inside the interval are
// folded into one restart at the earliest allowed time. The decision takes only restartMu, which is never held while waiting,
// so it is safe on the library's handler goroutine and under conn; the wait and the restart run on their own goroutine.
func (a *Adapter) requestRestart() {
	a.restartMu.Lock()
	if a.restartPending || a.ctx.Err() != nil {
		a.restartMu.Unlock()
		return
	}
	a.restartPending = true
	var wait <-chan time.Time
	if !a.lastRestart.IsZero() {
		if d := a.lastRestart.Add(redeliveryInterval).Sub(a.now()); d > 0 {
			wait = a.after(d)
		}
	}
	a.restartMu.Unlock()
	started := a.spawn(func() {
		if wait != nil {
			select {
			case <-wait:
			case <-a.ctx.Done():
				a.endRestart(false)
				return
			}
		}
		a.restart()
	})
	if !started {
		a.endRestart(false)
	}
}

func (a *Adapter) endRestart(restarted bool) {
	a.restartMu.Lock()
	a.restartPending = false
	if restarted {
		a.lastRestart = a.now()
	}
	a.restartMu.Unlock()
}

// restart waits for the delivery in progress (a.msgs), so the loops are never restarted in the middle of one, and does nothing
// while Distill does not want a connection or an unlink is running.
func (a *Adapter) restart() {
	if !a.msgs.Acquire(a.ctx, nil) {
		a.endRestart(false)
		return
	}
	defer a.msgs.Release()
	a.conn.Lock()
	defer a.conn.Unlock()
	if !a.wanted.Load() || a.unlinkPending.Load() || a.ctx.Err() != nil {
		a.endRestart(false)
		return
	}
	a.endRestart(true)
	a.stopLocked()
	a.startLocked()
}
