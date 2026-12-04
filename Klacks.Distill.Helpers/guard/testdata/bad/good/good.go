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

func read(ctx context.Context, cli *whatsmeow.Client, jid types.JID) {
	_, _ = cli.Store.Contacts.GetContact(ctx, jid)
	_, _ = cli.Store.LIDs.GetLIDForPN(ctx, jid)
	_, _ = cli.Store.LIDs.GetPNForLID(ctx, jid)
	_, _ = cli.GetGroupInfo(ctx, jid)
	_ = cli.Store.GetJID()
	_ = cli.Store.GetLID()
	_ = cli.Store.PushName
	_ = cli.Store.ID
}

func deviceName(name string) {
	store.DeviceProps.Os = &name
}

func version(ctx context.Context) {
	if v, err := whatsmeow.GetLatestVersion(ctx, nil); err == nil {
		store.SetWAVersion(*v)
	}
	store.SetOSInfo("Windows", [3]uint32{10, 0, 0})
}

type Adapter struct{}

func (*Adapter) linkDevice(ctx context.Context, cli *whatsmeow.Client) {
	_, _ = cli.GetQRChannel(ctx)
	_, _ = cli.PairPhone(ctx, "", false, whatsmeow.PairClientChrome, "Chrome (Windows)")
}

func (*Adapter) forgetDevice(ctx context.Context, cli *whatsmeow.Client) {
	_ = cli.Store.Delete(ctx)
}

func (*Adapter) unlinkDevice(ctx context.Context, cli *whatsmeow.Client) {
	_ = cli.WaitForConnection(time.Second)
	_ = cli.Logout(ctx)
}
