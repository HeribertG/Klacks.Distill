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
	waLog "go.mau.fi/whatsmeow/util/log"
	"google.golang.org/protobuf/proto"
)

func everything(cli *whatsmeow.Client) {
	ctx := context.Background()
	_, _ = cli.SendMessage(ctx, types.JID{}, nil)
	_ = cli.MarkRead(ctx, nil, time.Now(), types.JID{}, types.JID{})
	_ = cli.SendPresence(ctx, types.PresenceAvailable)
	_ = cli.ConnectContext(ctx)
	_, _, _ = cli.Store.Contacts.PutPushName(ctx, types.JID{}, "x")
	_ = cli.Logout(ctx)
	_ = cli.Store.Delete(ctx)
	_, _ = cli.GetQRChannel(ctx)
	cli.SynchronousAck = false
	cli.EnableAutoReconnect = true
	_ = &cli.EnableDecryptedEventBuffer
	_ = &whatsmeow.Client{SynchronousAck: false}
	_ = waLog.Stdout("x", "INFO", false)
	store.DeviceProps = nil
	store.DeviceProps.RequireFullSync = proto.Bool(true)
	store.DeviceProps.HistorySyncConfig.StorageQuotaMb = proto.Uint32(1)
	_ = &store.DeviceProps.Os
	whatsmeow.KeepAliveIntervalMin = time.Nanosecond
	_ = &whatsmeow.RequestFromPhoneDelay
	_ = os.WriteFile("x", nil, 0o600)
	_ = unsafe.Sizeof(0)
}
