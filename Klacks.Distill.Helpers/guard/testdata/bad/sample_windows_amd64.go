// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package bad

import (
	"context"

	"go.mau.fi/whatsmeow"
	"go.mau.fi/whatsmeow/types"
)

func onlyOnWindowsAmd64(cli *whatsmeow.Client) {
	_ = cli.SubscribePresence(context.Background(), types.JID{})
}
