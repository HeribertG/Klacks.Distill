// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package devname sets the companion device name to something other than the one allowed value; the guard must refuse it.
package devname

import (
	"go.mau.fi/whatsmeow/store"
)

func renamed(name string) {
	store.DeviceProps.Os = &name
	label := name
	store.DeviceProps.Os = &label
}
