// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package chain assigns a field of a library package variable; the guard needs an exact entry for it.
package chain

import (
	"go.mau.fi/whatsmeow/proto/waCompanionReg"
	"go.mau.fi/whatsmeow/store"
)

func platform() {
	store.DeviceProps.PlatformType = waCompanionReg.DeviceProps_CHROME.Enum()
}
