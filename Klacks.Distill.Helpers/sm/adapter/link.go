// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Linking by QR (plan E8), unlinking and forgetting the device.
package adapter

import (
	"context"
	"errors"
	"time"

	"github.com/google/uuid"
	"github.com/rs/zerolog"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/logsink"
)

const (
	linkWindow = 160 * time.Second
	// provisioningWindow is the library's own limit for the provisioning socket (provisioning.go:100).
	provisioningWindow = 2 * time.Minute
	// provisioningDrain bounds the wait for the library's last responses after the link context ended.
	provisioningDrain = 10 * time.Second
	reloadWait        = 5 * time.Second
)

// Link bounds the whole link by linkWindow; the engine cancels ctx on cancelLink.
func (a *Adapter) Link(ctx context.Context, method, phone string) {
	loop, cancel := context.WithTimeout(ctx, linkWindow)
	defer cancel()
	a.runLink(loop, method, phone)
}

// linkDevice runs one provisioning. Only QR is offered for Signal: a code link is refused. The provisioning context carries the
// Warn logger only, because the library logs the provisioning private keys at Trace (F10).
func (a *Adapter) linkDevice(ctx context.Context, method, _ string) {
	if method != contract.LinkQR {
		a.events.LinkFailed(contract.LinkNetworkRefused)
		return
	}
	a.linkOutdated.Store(false)
	a.linking.Store(true)
	defer a.linking.Store(false)
	a.events.State(contract.StateLinking)
	provisioningCtx := a.bridge.Logger(zerolog.WarnLevel).WithContext(ctx)
	a.followProvisioning(ctx, signalmeow.PerformProvisioning(provisioningCtx, a.container, a.deviceName, false))
}

// followProvisioning reports the QR, then either the linked account or exactly one failure reason. A linked account is idle: the
// engine keeps the last state after "linked", and no connection follows the link by itself (unlike WhatsApp).
func (a *Adapter) followProvisioning(ctx context.Context, responses chan signalmeow.ProvisioningResponse) {
	for {
		select {
		case r, ok := <-responses:
			if a.onProvisioning(ctx, r, ok) {
				return
			}
		case <-ctx.Done():
			a.drainProvisioning(ctx, responses)
			return
		}
	}
}

// drainProvisioning ends a link whose context ended: the library may be storing the device right now, so its responses are read
// until it closes the channel, at most provisioningDrain, and a device that arrives is still reported as linked.
func (a *Adapter) drainProvisioning(ctx context.Context, responses chan signalmeow.ProvisioningResponse) {
	timeout := a.after(provisioningDrain)
	for {
		select {
		case r, ok := <-responses:
			if a.onProvisioning(ctx, r, ok) {
				return
			}
		case <-timeout:
			a.events.LinkFailed(linkFailureReason(ctx.Err(), nil, a.linkOutdated.Load()))
			return
		}
	}
}

// onProvisioning handles one response and reports whether the link ended. After the phone scanned the code the library waits up to
// ten seconds for AllowContinue (provisioning.go:366-376); a link Distill cancelled is not continued, the library then gives up on
// its own context (provisioning.go:371-372).
func (a *Adapter) onProvisioning(ctx context.Context, r signalmeow.ProvisioningResponse, ok bool) bool {
	if !ok {
		a.events.LinkFailed(linkFailureReason(ctx.Err(), nil, a.linkOutdated.Load()))
		return true
	}
	switch r.State {
	case signalmeow.StateProvisioningURLReceived:
		if ctx.Err() == nil {
			a.events.LinkStep(contract.LinkQR, r.ProvisioningURL, a.now().Add(provisioningWindow))
		}
		return false
	case signalmeow.StateProvisioningProcessingResponse:
		if ctx.Err() == nil && r.AllowContinue != nil {
			r.AllowContinue()
		}
		return false
	case signalmeow.StateProvisioningDataReceived:
		a.finishLink(ctx, r.ProvisioningData)
		return true
	}
	a.events.LinkFailed(linkFailureReason(ctx.Err(), r.Err, a.linkOutdated.Load()))
	return true
}

// finishLink adopts the stored device. It runs on a context without the link's cancel: the device is stored already, so a cancel
// in the last moment must not leave a stored but unreported account.
func (a *Adapter) finishLink(ctx context.Context, data *store.DeviceData) {
	loadCtx, cancel := context.WithTimeout(context.WithoutCancel(ctx), reloadWait)
	defer cancel()
	if data == nil || !a.reload(loadCtx, data.ACI) {
		a.events.LinkFailed(contract.LinkNetworkRefused)
		return
	}
	a.events.Linked(a.makeSelf(loadCtx))
	a.events.State(contract.StateIdle)
}

// reload loads the device the provisioning stored and adopts it (which assigns the memory buffer again, F2).
func (a *Adapter) reload(ctx context.Context, aci uuid.UUID) bool {
	device, err := a.container.DeviceByACI(ctx, aci)
	if err != nil || device == nil {
		return false
	}
	a.adopt(device)
	return true
}

// linkFailureReason: the link context decides first (cancelled by Distill, or the link window ran out), then a 499 on the
// provisioning handshake, then the provisioning error (its own two-minute limit is a deadline too); anything else is a refusal.
func linkFailureReason(ctxErr, provisioningErr error, outdated bool) string {
	switch {
	case errors.Is(ctxErr, context.Canceled):
		return contract.LinkCancelled
	case outdated:
		return contract.LinkOutdated
	case errors.Is(ctxErr, context.DeadlineExceeded), errors.Is(provisioningErr, context.DeadlineExceeded):
		return contract.LinkExpired
	}
	return contract.LinkNetworkRefused
}

// Unlink removes this device from the account and, when the server confirmed it, from the local store (as the WhatsApp helper's
// logout does). It is unconfirmed when the device is not linked or the request did not succeed within the caller's 10 s.
func (a *Adapter) Unlink(ctx context.Context) bool {
	if !a.unlink(ctx) {
		return false
	}
	forgetCtx, cancel := context.WithTimeout(context.Background(), forgetWait)
	defer cancel()
	if a.forget(forgetCtx) != nil {
		a.log.WarnCode(logsink.CodeStoreError)
	}
	return true
}

// unlinkDevice sends DELETE /v1/devices/<own id> over the authed socket of the current client (waitConnected may start a new one).
func (a *Adapter) unlinkDevice(ctx context.Context) bool {
	if a.client() == nil {
		return false
	}
	return a.whileUnlinking(ctx, func() error {
		cli := a.client()
		if cli == nil {
			return errNoClient
		}
		return cli.Unlink(ctx)
	})
}

// whileUnlinking blocks restarts for the whole unlink, starts the loops if needed, waits for the connection and sends with the
// tripwire's unlinking window open.
func (a *Adapter) whileUnlinking(ctx context.Context, send func() error) bool {
	a.unlinkPending.Store(true)
	defer a.unlinkPending.Store(false)
	if !a.waitConnected(ctx) {
		return false
	}
	a.setUnlinking(true)
	defer a.setUnlinking(false)
	return send() == nil
}

func (a *Adapter) setUnlinking(on bool) {
	a.tripMu.Lock()
	a.unlinking = on
	a.tripMu.Unlock()
}

// waitConnected starts the loops when they are not running and waits until both sockets are up or ctx ends.
func (a *Adapter) waitConnected(ctx context.Context) bool {
	a.conn.Lock()
	a.wanted.Store(true)
	if !a.running {
		a.startLocked()
	}
	a.conn.Unlock()
	for !a.connected.Load() {
		select {
		case <-ctx.Done():
			return false
		case <-a.after(connectPoll):
		}
	}
	return true
}

// forgetDevice clears the keys, stops the loops and deletes the device from the local store. It writes nothing to the network.
func (a *Adapter) forgetDevice(ctx context.Context) error {
	a.conn.Lock()
	defer a.conn.Unlock()
	a.wanted.Store(false)
	a.running = false
	a.gen++
	a.connected.Store(false)
	cli := a.client()
	if cli == nil {
		return nil
	}
	clearErr := cli.ClearKeysAndDisconnect(ctx)
	a.cliMu.Lock()
	data := a.device.DeviceData
	a.cliMu.Unlock()
	return errors.Join(clearErr, a.container.DeleteDevice(ctx, &data))
}
