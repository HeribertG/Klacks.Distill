// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"errors"
	"runtime"
	"strings"
	"time"

	"go.mau.fi/whatsmeow"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/contract"
)

const (
	linkWindow        = 160 * time.Second
	pairDisplayLinux  = "Chrome (Linux)"
	pairDisplayWindow = "Chrome (Windows)"
)

type qrStep int

const (
	qrCode qrStep = iota
	qrSuccess
	qrExpired
	qrOutdated
	qrRefused
)

// classify sorts one QR channel item. Passkey events and anything unknown refuse the link (P13): the helper has no UI for them.
func classify(item whatsmeow.QRChannelItem) qrStep {
	switch item.Event {
	case whatsmeow.QRChannelEventCode:
		return qrCode
	case whatsmeow.QRChannelSuccess.Event:
		return qrSuccess
	case whatsmeow.QRChannelTimeout.Event:
		return qrExpired
	case whatsmeow.QRChannelClientOutdated.Event:
		return qrOutdated
	}
	return qrRefused
}

// Link bounds only the QR loop by linkWindow. The connection itself is made with Client.Connect (client lifetime), because
// at whatsmeow 3fe87b2 the frame socket's read pump, keepAliveLoop, handlerQueueLoop and the 515 reconnect after pairing all
// derive from the context given to the connect call; a link context would close the socket right after `linked` (C1).
func (a *Adapter) Link(ctx context.Context, method, phone string) {
	loop, cancel := context.WithTimeout(ctx, linkWindow)
	defer cancel()
	a.mu.Lock()
	a.linking, a.linkDropped = true, false
	a.mu.Unlock()
	defer func() {
		a.mu.Lock()
		a.linking = false
		a.mu.Unlock()
	}()
	a.runLink(loop, method, phone)
}

// linkFailureReason maps the end of a link to the contract's reasons: the context decides first (cancelled by Distill, or the
// link window ran out), then the last QR channel item. The channel also reports "timeout" when the server closed the socket
// before the codes ran out; the adapter saw that drop and says so (networkRefused instead of expired).
func linkFailureReason(step qrStep, ctxErr error, dropped bool) string {
	switch {
	case errors.Is(ctxErr, context.Canceled):
		return contract.LinkCancelled
	case errors.Is(ctxErr, context.DeadlineExceeded):
		return contract.LinkExpired
	case step == qrOutdated:
		return contract.LinkOutdated
	case step == qrExpired && !dropped:
		return contract.LinkExpired
	}
	return contract.LinkNetworkRefused
}

// failLink ends a link that did not succeed: the socket is closed and exactly one reason is reported, whatever ended it.
func (a *Adapter) failLink(ctx context.Context, step qrStep) {
	a.cli.Disconnect()
	a.mu.Lock()
	dropped := a.linkDropped
	a.mu.Unlock()
	a.events.LinkFailed(linkFailureReason(step, ctx.Err(), dropped))
}

func (a *Adapter) linkDevice(ctx context.Context, method, phone string) {
	qr, err := a.cli.GetQRChannel(ctx)
	if err != nil {
		a.failLink(ctx, qrRefused)
		return
	}
	if err := a.cli.Connect(); err != nil {
		a.failLink(ctx, qrRefused)
		return
	}
	a.events.State(contract.StateLinking)
	codeAsked := false
	for {
		select {
		case <-ctx.Done():
			a.failLink(ctx, qrRefused)
			return
		case item, ok := <-qr:
			if !ok {
				a.failLink(ctx, qrRefused)
				return
			}
			step := classify(item)
			switch step {
			case qrCode:
				if method == contract.LinkQR {
					a.events.LinkStep(contract.LinkQR, item.Code, a.now().Add(item.Timeout))
				} else if !codeAsked {
					codeAsked = true
					code, err := a.cli.PairPhone(ctx, strings.TrimPrefix(phone, "+"), true, whatsmeow.PairClientChrome, pairDisplayName())
					if err != nil {
						a.failLink(ctx, qrRefused)
						return
					}
					a.events.LinkStep(contract.LinkCode, code, a.now().Add(linkWindow))
				}
			case qrSuccess:
				return
			default:
				a.failLink(ctx, step)
				return
			}
		}
	}
}

func pairDisplayName() string {
	if runtime.GOOS == "windows" {
		return pairDisplayWindow
	}
	return pairDisplayLinux
}
