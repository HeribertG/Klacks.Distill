// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Linux part of the lifetime binding: own process group and umask 077 before anything else runs.

package lifetime

import "syscall"

const (
	privateUmask = 0o077
	WatchParent  = true
)

// Prepare runs as the first action: own process group, private file mode for everything SQLite creates.
func Prepare() error {
	syscall.Umask(privateUmask)
	return syscall.Setpgid(0, 0)
}
