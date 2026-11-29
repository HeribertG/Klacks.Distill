// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package bad

import "go.mau.fi/whatsmeow"

func onlyOnLinuxArm64(cli *whatsmeow.Client) {
	cli.SetForceActiveDeliveryReceipts(true)
}
