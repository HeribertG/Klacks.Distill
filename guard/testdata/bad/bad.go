// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package bad holds every violation the guard must catch; it is never built into a helper.
package bad

import (
	"context"
	"os"
	"time"
	"unsafe"

	"go.mau.fi/whatsmeow"
	"go.mau.fi/whatsmeow/store"
	"go.mau.fi/whatsmeow/types"
)

func everything(cli *whatsmeow.Client) {
	ctx := context.Background()
	_, _ = cli.SendMessage(ctx, types.JID{}, nil)
	_ = cli.MarkRead(ctx, nil, time.Now(), types.JID{}, types.JID{})
	_ = cli.SendPresence(ctx, types.PresenceAvailable)
	_ = cli.ConnectContext(ctx)
	_, _, _ = cli.Store.Contacts.PutPushName(ctx, types.JID{}, "x")
	_ = cli.Logout(ctx)
	_, _ = cli.GetQRChannel(ctx)
	cli.SynchronousAck = false
	cli.EnableAutoReconnect = true
	_ = &cli.EnableDecryptedEventBuffer
	_ = &whatsmeow.Client{SynchronousAck: false}
	store.DeviceProps = nil
	whatsmeow.KeepAliveIntervalMin = time.Nanosecond
	_ = &whatsmeow.RequestFromPhoneDelay
	_ = os.WriteFile("x", nil, 0o600)
	_ = unsafe.Sizeof(0)
}
