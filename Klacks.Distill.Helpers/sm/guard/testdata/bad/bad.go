// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package bad holds the four violations TestTheSignalGuardCatchesTheBadSample expects; it is never built into a helper.
package bad

import (
	"context"

	"go.mau.fi/mautrix-signal/pkg/libsignalgo"
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
)

func everything(ctx context.Context, cli *signalmeow.Client, to libsignalgo.ServiceID) {
	_ = cli.SendMessage(ctx, to, nil)
	_, _ = cli.LookupPhone(ctx, 1)
	_ = cli.UpdateDeviceName(ctx, "x")
	cli.SyncContactsOnConnect = true
}
