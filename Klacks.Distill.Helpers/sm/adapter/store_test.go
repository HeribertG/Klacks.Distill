// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"bytes"
	"context"
	"os"
	"path/filepath"
	"testing"
)

const sqliteMagic = "SQLite format 3"

var storeTestKey = bytes.Repeat([]byte{7}, 32)

func TestOpenStoreRunsTheMigrationsOnTheEncryptedFile(t *testing.T) {
	path := filepath.Join(t.TempDir(), "store.db")
	ctx := context.Background()

	db, container, err := openStore(ctx, path, storeTestKey)
	if err != nil {
		t.Fatalf("openStore: %v", err)
	}

	devices, err := container.GetAllDevices(ctx)
	if err != nil {
		t.Fatalf("GetAllDevices: %v", err)
	}
	if len(devices) != 0 {
		t.Fatalf("a fresh store holds %d devices, want 0", len(devices))
	}

	var foreignKeys int
	if err := db.QueryRow("PRAGMA foreign_keys").Scan(&foreignKeys); err != nil {
		t.Fatal(err)
	}
	if foreignKeys != 1 {
		t.Fatalf("PRAGMA foreign_keys = %d, want 1", foreignKeys)
	}

	if err := db.Close(); err != nil {
		t.Fatal(err)
	}
	content, err := os.ReadFile(path)
	if err != nil {
		t.Fatal(err)
	}
	if len(content) == 0 || bytes.Contains(content, []byte(sqliteMagic)) {
		t.Fatal("the store file is empty or readable as plain SQLite")
	}
}
