// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

//go:build !windows

// Unix check: mode 0700 or stricter (no group or other bits) and owned by the current user.

package storefs

import (
	"errors"
	"io/fs"
	"os"
	"syscall"
)

const groupOtherBits = 0o077

func checkPath(path string, mustExist, _ bool) error {
	info, err := os.Stat(path)
	if errors.Is(err, fs.ErrNotExist) && !mustExist {
		return nil
	}
	if err != nil || info.Mode().Perm()&groupOtherBits != 0 {
		return errTooWide
	}
	if st, ok := info.Sys().(*syscall.Stat_t); !ok || int(st.Uid) != os.Getuid() {
		return errTooWide
	}
	return nil
}
