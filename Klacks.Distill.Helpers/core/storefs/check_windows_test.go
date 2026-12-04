// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package storefs

import (
	"errors"
	"os"
	"path/filepath"
	"testing"

	"golang.org/x/sys/windows"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
)

func currentSID(t *testing.T) string {
	t.Helper()
	user, err := windows.GetCurrentProcessToken().GetTokenUser()
	if err != nil {
		t.Fatal(err)
	}
	return user.User.Sid.String()
}

func setProtectedDACL(t *testing.T, dir, sddl string) {
	t.Helper()
	sd, err := windows.SecurityDescriptorFromString(sddl)
	if err != nil {
		t.Fatal(err)
	}
	dacl, _, err := sd.DACL()
	if err != nil {
		t.Fatal(err)
	}
	info := windows.DACL_SECURITY_INFORMATION | windows.PROTECTED_DACL_SECURITY_INFORMATION
	if err := windows.SetNamedSecurityInfo(dir, windows.SE_FILE_OBJECT, windows.SECURITY_INFORMATION(info), nil, nil, dacl, nil); err != nil {
		t.Fatal(err)
	}
}

func TestADistillStyleFolderPasses(t *testing.T) {
	dir := t.TempDir()
	sid := currentSID(t)
	setProtectedDACL(t, dir, "D:P(A;OICI;FA;;;"+sid+")(A;OICI;FA;;;SY)")
	store := filepath.Join(dir, "store.db")
	if err := Check(store); err != nil {
		t.Fatalf("a private folder without the file: %v", err)
	}
	if err := os.WriteFile(store, []byte("x"), 0o600); err != nil {
		t.Fatal(err)
	}
	if err := Check(store); err != nil {
		t.Fatalf("a private folder with the inherited file: %v", err)
	}
}

func TestAFolderThatUsersCanReadIsTooWide(t *testing.T) {
	dir := t.TempDir()
	sid := currentSID(t)
	setProtectedDACL(t, dir, "D:P(A;OICI;FA;;;"+sid+")(A;OICI;FA;;;SY)(A;OICI;FR;;;BU)")
	if err := Check(filepath.Join(dir, "store.db")); !errors.Is(err, session.ErrStoreModeTooWide) {
		t.Fatalf("got %v", err)
	}
}

func TestAnUnprotectedTempFolderIsTooWide(t *testing.T) {
	if err := Check(filepath.Join(t.TempDir(), "store.db")); !errors.Is(err, session.ErrStoreModeTooWide) {
		t.Fatalf("got %v", err)
	}
}

func TestAMissingFolderIsTooWide(t *testing.T) {
	if err := Check(filepath.Join(t.TempDir(), "missing", "store.db")); !errors.Is(err, session.ErrStoreModeTooWide) {
		t.Fatalf("got %v", err)
	}
}
