// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"errors"
	"runtime"
	"strings"
	"time"

	"go.mau.fi/whatsmeow"

	"github.com/HeribertG/Klacks.Distill.Helpers/core/contract"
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
	a.linkCancel = cancel
	a.mu.Unlock()
	a.linkDevice(loop, method, phone)
}

func (a *Adapter) CancelLink() {
	a.mu.Lock()
	cancel := a.linkCancel
	a.mu.Unlock()
	if cancel != nil {
		cancel()
	}
}

func (a *Adapter) linkDevice(ctx context.Context, method, phone string) {
	qr, err := a.cli.GetQRChannel(ctx)
	if err != nil {
		a.events.LinkFailed(contract.LinkNetworkRefused)
		return
	}
	if err := a.cli.Connect(); err != nil {
		a.events.LinkFailed(contract.LinkNetworkRefused)
		return
	}
	a.events.State(contract.StateLinking)
	codeAsked := false
	for {
		select {
		case <-ctx.Done():
			a.cli.Disconnect()
			if errors.Is(ctx.Err(), context.Canceled) {
				a.events.LinkFailed(contract.LinkCancelled)
			} else {
				a.events.LinkFailed(contract.LinkExpired)
			}
			return
		case item, ok := <-qr:
			if !ok {
				return
			}
			switch classify(item) {
			case qrCode:
				if method == contract.LinkQR {
					a.events.LinkStep(contract.LinkQR, item.Code, a.now().Add(item.Timeout))
				} else if !codeAsked {
					codeAsked = true
					code, err := a.cli.PairPhone(ctx, strings.TrimPrefix(phone, "+"), true, whatsmeow.PairClientChrome, pairDisplayName())
					if err != nil {
						a.cli.Disconnect()
						a.events.LinkFailed(contract.LinkNetworkRefused)
						return
					}
					a.events.LinkStep(contract.LinkCode, code, a.now().Add(linkWindow))
				}
			case qrSuccess:
				return
			case qrExpired:
				a.cli.Disconnect()
				a.events.LinkFailed(contract.LinkExpired)
				return
			case qrOutdated:
				a.cli.Disconnect()
				a.events.LinkFailed(contract.LinkOutdated)
				return
			default:
				a.cli.Disconnect()
				a.events.LinkFailed(contract.LinkNetworkRefused)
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
