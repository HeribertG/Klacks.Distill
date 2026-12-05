// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package bypass holds ways around the first version of the guard with the Signal library; TestEverySignalBypassIsCaught
// expects exactly the findings it lists.
package bypass

import (
	"context"
	"net/http"

	"go.mau.fi/mautrix-signal/pkg/libsignalgo"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/protobuf/signalpb"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web"
)

func generic[T interface {
	UpdateDeviceName(context.Context, string) error
}](ctx context.Context, t T) {
	_ = t.UpdateDeviceName(ctx, "x")
}

func interfaces(ctx context.Context, cli *signalmeow.Client, to libsignalgo.ServiceID) {
	var s interface {
		SendMessage(context.Context, libsignalgo.ServiceID, *signalpb.Content) signalmeow.SendMessageResult
	} = cli
	_ = s.SendMessage(ctx, to, nil)
	generic(ctx, cli)
}

func fields(cli *signalmeow.Client, device *store.Device, buffer store.EventBuffer) {
	(cli.SyncContactsOnConnect) = true
	for _, cli.SyncContactsOnConnect = range []bool{true} {
	}
	false := true
	cli.SyncContactsOnConnect = false
	*web.SignalHTTPClient = http.Client{}
	filter := http.DefaultTransport
	web.SignalHTTPClient.Transport = filter
	device.EventBuffer = buffer
	_ = &cli.SyncContactsOnConnect
	client := web.SignalHTTPClient
	client.Transport = filter
	_, _ = web.SignalHTTPClient.Get("https://example.invalid")
	web.SignalHTTPClient.Transport.(*http.Transport).Proxy = nil
	previous := web.SignalHTTPClient.Transport
	_ = previous
}

func literal(plaintext []byte) *store.BufferedEvent {
	return &store.BufferedEvent{Plaintext: plaintext}
}
