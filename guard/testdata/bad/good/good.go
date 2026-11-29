// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package good holds every use the guard must accept.
package good

import (
	"context"
	"time"

	"go.mau.fi/whatsmeow"
	"go.mau.fi/whatsmeow/store"
	"go.mau.fi/whatsmeow/types"
	"go.mau.fi/whatsmeow/types/events"
)

const unifiedSessionInterval = 24 * time.Hour

func start(device *store.Device) *whatsmeow.Client {
	cli := whatsmeow.NewClient(device, nil)
	cli.SynchronousAck = true
	cli.EnableDecryptedEventBuffer = false
	cli.ManualHistorySyncDownload = true
	cli.AutomaticMessageRerequestFromPhone = false
	cli.UnifiedSessionInterval = unifiedSessionInterval
	cli.SendReportingTokens = false
	cli.UseRetryMessageStore = false
	cli.EnableAutoReconnect = false
	cli.AddEventHandlerWithSuccessStatus(func(evt any) bool {
		_, ok := evt.(*events.Connected)
		return ok
	})
	_ = cli.Connect()
	_ = cli.IsConnected() && cli.IsLoggedIn()
	cli.Disconnect()
	_ = types.NewJID("1", types.DefaultUserServer).ToNonAD()
	return cli
}

func linkDevice(ctx context.Context, cli *whatsmeow.Client) {
	_, _ = cli.GetQRChannel(ctx)
	_, _ = cli.PairPhone(ctx, "", false, whatsmeow.PairClientChrome, "Chrome (Windows)")
}

func unlinkDevice(ctx context.Context, cli *whatsmeow.Client) {
	_ = cli.WaitForConnection(time.Second)
	_ = cli.Logout(ctx)
}
