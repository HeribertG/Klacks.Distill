// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package bypass holds ways around the call guard's first version; TestEveryBypassIsCaught expects one finding per line.
package bypass

import (
	"context"
	"time"

	"go.mau.fi/whatsmeow"
	"go.mau.fi/whatsmeow/proto/waCompanionReg"
	"go.mau.fi/whatsmeow/store"
	"go.mau.fi/whatsmeow/types"
	"go.mau.fi/whatsmeow/types/events"
)

type presence interface {
	SendPresence(context.Context, types.Presence) error
}

func generic[T interface {
	SendPresence(context.Context, types.Presence) error
}](ctx context.Context, t T) {
	_ = t.SendPresence(ctx, types.PresenceAvailable)
}

func fields(ctx context.Context, cli *whatsmeow.Client) {
	(cli.EnableAutoReconnect) = true
	for _, cli.EnableAutoReconnect = range []bool{false} {
	}
	false := true
	cli.EnableAutoReconnect = false
	unifiedSessionInterval := time.Nanosecond
	cli.UnifiedSessionInterval = unifiedSessionInterval
	cli.UnifiedSessionInterval += time.Hour
	whatsmeow.KeepAliveIntervalMin++
	_ = &(cli.EnableAutoReconnect)
	*store.DeviceProps = waCompanionReg.DeviceProps{}
	p := cli
	*p = whatsmeow.Client{}
	props := store.DeviceProps
	_ = props
	_ = store.DeviceProps.GetOs()
	history := store.DeviceProps.HistorySyncConfig
	history.StorageQuotaMb = nil
}

func interfaces(ctx context.Context, cli *whatsmeow.Client) {
	var s presence = cli
	_ = s.SendPresence(ctx, types.PresenceAvailable)
	var a any = cli
	_ = a.(presence).SendPresence(ctx, types.PresenceAvailable)
	generic(ctx, cli)
}

func instanceFields(cli *whatsmeow.Client, info *types.MessageInfo) types.JID {
	cli.WebSocketHeaders.Set("X", "y")
	headers := cli.WebSocketHeaders
	headers["X"] = nil
	whole := *cli
	_ = whole
	cli.WebSocketHeaders["X"] = nil
	set := cli.WebSocketHeaders.Set
	set("X", "y")
	sender := info.Sender
	_ = cli.Store.PushName
	_ = len(cli.WebSocketHeaders)
	if cli.Store.ID == nil {
		return sender
	}
	return cli.Store.ID.ToNonAD()
}

func plainUses(cli *whatsmeow.Client, evt any) {
	switch e := evt.(type) {
	case *events.Message:
		_ = e.Info.Sender
	case *events.Receipt:
		_ = e.MessageIDs
	}
	cli.Store.ID.User = ""
}
