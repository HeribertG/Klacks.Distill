// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package storefs checks that the store folder and file are private to the service account (contract storeModeTooWide).
package storefs

import (
	"path/filepath"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
)

var errTooWide = session.ErrStoreModeTooWide

// Check returns session.ErrStoreModeTooWide when the folder of storePath or the file is readable by anyone else.
func Check(storePath string) error {
	if err := checkPath(filepath.Dir(storePath), true, false); err != nil {
		return err
	}
	return checkPath(storePath, false, true)
}
