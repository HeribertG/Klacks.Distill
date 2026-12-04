// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package sqlitestore

import (
	"bytes"
	"context"
	"errors"
	"os"
	"path/filepath"
	"strings"
	"testing"

	"go.mau.fi/whatsmeow/store/sqlstore"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
)

var testKey = bytes.Repeat([]byte{7}, 32)
var otherKey = bytes.Repeat([]byte{8}, 32)

const plaintext = "PLAINTEXT-CANARY-NOT-A-REAL-VALUE"

const sqliteMagic = "SQLite format 3"

func TestNothingReadableOnDisk(t *testing.T) {
	path := filepath.Join(t.TempDir(), "store.db")
	db, err := Open(path, testKey)
	if err != nil {
		t.Fatal(err)
	}
	if _, err := db.Exec(`CREATE TABLE canary (v TEXT)`); err != nil {
		t.Fatal(err)
	}
	if _, err := db.Exec(`INSERT INTO canary VALUES (?)`, plaintext); err != nil {
		t.Fatal(err)
	}
	if err := db.Close(); err != nil {
		t.Fatal(err)
	}
	content, err := os.ReadFile(path)
	if err != nil {
		t.Fatalf("the main file must exist after close: %v", err)
	}
	if len(content) == 0 {
		t.Fatal("the main file is empty")
	}
	for _, suffix := range []string{"", "-journal", "-wal", "-shm"} {
		content, err := os.ReadFile(path + suffix)
		if errors.Is(err, os.ErrNotExist) {
			continue
		}
		if err != nil {
			t.Fatal(err)
		}
		if bytes.Contains(content, []byte(plaintext)) || bytes.Contains(content, []byte(sqliteMagic)) {
			t.Fatalf("%q holds readable content", suffix)
		}
	}
}

func TestTheWrongKeyIsUnreadable(t *testing.T) {
	path := filepath.Join(t.TempDir(), "store.db")
	db, err := Open(path, testKey)
	if err != nil {
		t.Fatal(err)
	}
	if _, err := db.Exec(`CREATE TABLE t (v TEXT)`); err != nil {
		t.Fatal(err)
	}
	if err := db.Close(); err != nil {
		t.Fatal(err)
	}
	if _, err := Open(path, otherKey); !errors.Is(err, session.ErrStoreUnreadable) {
		t.Fatalf("got %v", err)
	}
	reopened, err := Open(path, testKey)
	if err != nil {
		t.Fatalf("the right key must still open the store: %v", err)
	}
	_ = reopened.Close()
}

func TestWhatsmeowStoreUpgradesOnIt(t *testing.T) {
	db, err := Open(filepath.Join(t.TempDir(), "store.db"), testKey)
	if err != nil {
		t.Fatal(err)
	}
	t.Cleanup(func() { _ = db.Close() })
	container := sqlstore.NewWithDB(db, "sqlite3", nil)
	if err := container.Upgrade(context.Background()); err != nil {
		t.Fatalf("H2: %v", err)
	}
	device, err := container.GetFirstDevice(context.Background())
	if err != nil || device == nil || device.ID != nil {
		t.Fatalf("a fresh store has one unpaired device: %v %v", device, err)
	}
}

func TestTheJournalOfAnOpenTransactionIsEncrypted(t *testing.T) {
	path := filepath.Join(t.TempDir(), "store.db")
	db, err := Open(path, testKey)
	if err != nil {
		t.Fatal(err)
	}
	t.Cleanup(func() { _ = db.Close() })
	if _, err := db.Exec(`CREATE TABLE canary (v TEXT)`); err != nil {
		t.Fatal(err)
	}
	if _, err := db.Exec(`INSERT INTO canary VALUES (?)`, plaintext); err != nil {
		t.Fatal(err)
	}
	tx, err := db.Begin()
	if err != nil {
		t.Fatal(err)
	}
	defer func() { _ = tx.Rollback() }()
	if _, err := tx.Exec(`UPDATE canary SET v = 'overwritten'`); err != nil {
		t.Fatal(err)
	}
	journal, err := os.ReadFile(path + "-journal")
	if err != nil {
		t.Fatalf("an open write transaction in DELETE mode must have a journal: %v", err)
	}
	if len(journal) == 0 {
		t.Fatal("the journal is empty, so the scan proves nothing")
	}
	if bytes.Contains(journal, []byte(plaintext)) {
		t.Fatal("the journal holds the old page in clear")
	}
}

func TestJournalModeStaysDeleteAfterTheLibraryUpgrade(t *testing.T) {
	db, err := Open(filepath.Join(t.TempDir(), "store.db"), testKey)
	if err != nil {
		t.Fatal(err)
	}
	t.Cleanup(func() { _ = db.Close() })
	if err := sqlstore.NewWithDB(db, "sqlite3", nil).Upgrade(context.Background()); err != nil {
		t.Fatal(err)
	}
	var mode string
	if err := db.QueryRow(`PRAGMA journal_mode`).Scan(&mode); err != nil || mode != "delete" {
		t.Fatalf("journal_mode = %q (%v)", mode, err)
	}
}

func TestAPathWithSpacesAndURICharactersWorks(t *testing.T) {
	dir := filepath.Join(t.TempDir(), "with space #1 %41 &x")
	if err := os.MkdirAll(dir, 0o700); err != nil {
		t.Skipf("the file system refuses this folder name: %v", err)
	}
	path := filepath.Join(dir, "store.db")
	db, err := Open(path, testKey)
	if err != nil {
		t.Fatal(err)
	}
	if _, err := db.Exec(`CREATE TABLE t (v TEXT)`); err != nil {
		t.Fatal(err)
	}
	if err := db.Close(); err != nil {
		t.Fatal(err)
	}
	if info, err := os.Stat(path); err != nil || info.Size() == 0 {
		t.Fatalf("the store must be created exactly at the given path: %v", err)
	}
}

func TestTheKeyIsNotInTheDSN(t *testing.T) {
	if strings.Contains(dsn("/x/store.db"), "key") {
		t.Fatal("the key must never be in the DSN")
	}
}

func TestTheDSNNamesTheEncryptingVFS(t *testing.T) {
	if !strings.Contains(dsn("/x/store.db"), "vfs=adiantum") {
		t.Fatal("the DSN must select the adiantum VFS")
	}
}
