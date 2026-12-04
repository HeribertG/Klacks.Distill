// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package bad

import (
	"context"

	"go.mau.fi/whatsmeow"
	"go.mau.fi/whatsmeow/types"
)

func viaInterface(cli *whatsmeow.Client) {
	var presence interface {
		SendPresence(context.Context, types.Presence) error
	} = cli
	_ = presence.SendPresence(context.Background(), types.PresenceAvailable)
}
