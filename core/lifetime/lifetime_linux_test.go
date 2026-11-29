// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package lifetime

import (
	"os"
	"path/filepath"
	"syscall"
	"testing"
)

const (
	requestedFileMode = 0o666
	expectedFileMode  = 0o600
	looseUmask        = 0o022
)

func TestPrepareSetsOwnProcessGroupAndUmask077(t *testing.T) {
	old := syscall.Umask(looseUmask)
	t.Cleanup(func() { syscall.Umask(old) })
	if err := Prepare(); err != nil {
		t.Fatal(err)
	}
	if syscall.Getpgrp() != syscall.Getpid() {
		t.Fatalf("pgrp %d is not the own pid %d", syscall.Getpgrp(), syscall.Getpid())
	}
	path := filepath.Join(t.TempDir(), "created")
	f, err := os.OpenFile(path, os.O_CREATE|os.O_WRONLY, requestedFileMode)
	if err != nil {
		t.Fatal(err)
	}
	_ = f.Close()
	info, err := os.Stat(path)
	if err != nil {
		t.Fatal(err)
	}
	if info.Mode().Perm() != expectedFileMode {
		t.Fatalf("a file created after Prepare has mode %o, want %o", info.Mode().Perm(), expectedFileMode)
	}
}

func TestParentWatchIsOnForLinux(t *testing.T) {
	if !WatchParent {
		t.Fatal("the parent watch must run on Linux")
	}
}
