// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

//go:build !windows

package storefs

import (
	"errors"
	"os"
	"path/filepath"
	"testing"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
)

const (
	privateDirMode  = 0o700
	wideDirMode     = 0o750
	privateFileMode = 0o600
	wideFileMode    = 0o644
)

func makeFolder(t *testing.T, mode os.FileMode) string {
	t.Helper()
	dir := filepath.Join(t.TempDir(), "link")
	if err := os.Mkdir(dir, mode); err != nil {
		t.Fatal(err)
	}
	if err := os.Chmod(dir, mode); err != nil {
		t.Fatal(err)
	}
	return dir
}

func TestAPrivateFolderPasses(t *testing.T) {
	dir := makeFolder(t, privateDirMode)
	store := filepath.Join(dir, "store.db")
	if err := Check(store); err != nil {
		t.Fatalf("folder without file: %v", err)
	}
	if err := os.WriteFile(store, []byte("x"), privateFileMode); err != nil {
		t.Fatal(err)
	}
	if err := Check(store); err != nil {
		t.Fatalf("folder with file: %v", err)
	}
}

func TestAFolderWithGroupBitsIsTooWide(t *testing.T) {
	dir := makeFolder(t, wideDirMode)
	if err := Check(filepath.Join(dir, "store.db")); !errors.Is(err, session.ErrStoreModeTooWide) {
		t.Fatalf("got %v", err)
	}
}

func TestAWorldReadableFileIsTooWide(t *testing.T) {
	dir := makeFolder(t, privateDirMode)
	store := filepath.Join(dir, "store.db")
	if err := os.WriteFile(store, []byte("x"), wideFileMode); err != nil {
		t.Fatal(err)
	}
	if err := os.Chmod(store, wideFileMode); err != nil {
		t.Fatal(err)
	}
	if err := Check(store); !errors.Is(err, session.ErrStoreModeTooWide) {
		t.Fatalf("got %v", err)
	}
}

func TestAMissingFolderIsTooWide(t *testing.T) {
	if err := Check(filepath.Join(t.TempDir(), "missing", "store.db")); !errors.Is(err, session.ErrStoreModeTooWide) {
		t.Fatalf("got %v", err)
	}
}
