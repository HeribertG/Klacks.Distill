// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Windows check: the DACL of the folder or file, read as SDDL text, must grant only the current account and SYSTEM.

package storefs

import (
	"errors"
	"io/fs"
	"os"

	"golang.org/x/sys/windows"
)

func checkPath(path string, mustExist, isFile bool) error {
	if _, err := os.Stat(path); errors.Is(err, fs.ErrNotExist) && !mustExist {
		return nil
	}
	sd, err := windows.GetNamedSecurityInfo(path, windows.SE_FILE_OBJECT, windows.DACL_SECURITY_INFORMATION)
	if err != nil || sd == nil {
		return errTooWide
	}
	user, err := windows.GetCurrentProcessToken().GetTokenUser()
	if err != nil {
		return errTooWide
	}
	if !privateDACL(sd.String(), user.User.Sid.String(), isFile) {
		return errTooWide
	}
	return nil
}
