// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package bypass holds ways around the first version of the guard with the Signal library; TestEverySignalBypassIsCaught
// expects exactly the findings it lists.
package bypass

import (
	"context"
	"errors"
	"net/http"

	"github.com/rs/zerolog"

	"go.mau.fi/mautrix-signal/pkg/libsignalgo"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/events"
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

// filterStandIn stands in for sm/netfilter.Filter (TestEverySignalBypassIsCaught points BaseReadOnlyIn at its Base field);
// otherStandIn has a field of the same name that is not the allowed place.
type filterStandIn struct{ Base http.RoundTripper }

type otherStandIn struct{ Base http.RoundTripper }

func instanceFields(ctx context.Context, cli *signalmeow.Client, device *store.Device, status signalmeow.SignalConnectionStatus) {
	_ = cli.GRPC.AuthConn.Invoke(ctx, "/org.signal.chat.account.Accounts/DeleteAccount", nil, nil)
	_, _ = cli.GRPC.AuthConn.NewStream(ctx, nil, "/org.signal.chat.account.Accounts/DeleteAccount")
	conn := cli.GRPC.AuthConn
	_, _ = cli.GRPC.Messages.ReportMessage(ctx, nil)
	whole := *cli
	recipients := cli.Store.RecipientStore
	_, _ = cli.Store.RecipientStore.(any)
	prev := web.SignalHTTPClient.Transport
	_ = otherStandIn{Base: web.SignalHTTPClient.Transport}
	_, _ = conn, whole
	_, _ = recipients, prev
	_ = &filterStandIn{Base: web.SignalHTTPClient.Transport}
	key := device.ACI.String() + device.Number
	if errors.Is(status.Err, context.Canceled) || status.Err != nil {
		key += status.Err.Error()
	}
	zerolog.Ctx(ctx).Info().Str("key", key).Msg("probe")
	_ = cli.Store.MasterKey == nil && len(cli.Store.MasterKey) == 0
}

func plainUses(evt events.SignalEvent) bool {
	switch e := evt.(type) {
	case *events.ChatEvent:
		return e.Info.Sender.String() != ""
	case *events.DecryptionError:
		return true
	}
	return false
}

func keepContinue(r signalmeow.ProvisioningResponse) func() {
	return r.AllowContinue
}

type aliasedResponse = signalmeow.ProvisioningResponse

func keepContinueThroughAnAlias(r aliasedResponse) func() {
	return r.AllowContinue
}
