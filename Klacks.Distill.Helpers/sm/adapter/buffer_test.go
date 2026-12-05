// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"bytes"
	"context"
	"crypto/sha256"
	"database/sql"
	"errors"
	"os"
	"path/filepath"
	"testing"
	"time"

	"github.com/google/uuid"
	"go.mau.fi/mautrix-signal/pkg/libsignalgo"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/store"
)

const (
	canaryPlaintext  = "canary-7Q2"
	controlPlaintext = "control-4K8"
	backupKeyLength  = 32
)

var storeFileSuffixes = []string{"", "-journal", "-wal", "-shm"}

func TestEventBufferMapsNotFoundToNilNil(t *testing.T) {
	buffer := newEventBuffer()
	got, err := buffer.GetBufferedEvent(context.Background(), sha256.Sum256([]byte("unknown")))
	if err != nil || got != nil {
		t.Fatalf("not found = (%v, %v), want (nil, nil): the library reads a non-nil error as a failure", got, err)
	}
}

func TestEventBufferPutGetClearFollowsTheLibraryContract(t *testing.T) {
	ctx := context.Background()
	buffer := newEventBuffer()
	hash := sha256.Sum256([]byte("envelope"))

	if err := buffer.PutBufferedEvent(ctx, hash, []byte("plain"), 99); err != nil {
		t.Fatal(err)
	}
	pending, err := buffer.GetBufferedEvent(ctx, hash)
	if err != nil || pending == nil {
		t.Fatalf("pending = (%v, %v)", pending, err)
	}
	if string(pending.Plaintext) != "plain" || pending.ServerTimestamp != 99 || pending.InsertTimestamp == 0 {
		t.Fatalf("pending event %+v", pending)
	}

	if err := buffer.ClearBufferedEventPlaintext(ctx, hash); err != nil {
		t.Fatal(err)
	}
	processed, err := buffer.GetBufferedEvent(ctx, hash)
	if err != nil || processed == nil || processed.Plaintext != nil {
		t.Fatalf("processed = (%+v, %v), want a non-nil event with nil plaintext", processed, err)
	}

	if err := buffer.DeleteBufferedEventsOlderThan(ctx, time.Now().Add(time.Hour)); err != nil {
		t.Fatal(err)
	}
	gone, err := buffer.GetBufferedEvent(ctx, hash)
	if err != nil || gone != nil {
		t.Fatalf("after delete = (%+v, %v), want (nil, nil)", gone, err)
	}
}

func eventBufferRows(t *testing.T, db *sql.DB) int {
	t.Helper()
	var n int
	if err := db.QueryRow("SELECT count(*) FROM signalmeow_event_buffer").Scan(&n); err != nil {
		t.Fatal(err)
	}
	return n
}

func TestTheInMemoryBufferWritesNothingToTheStore(t *testing.T) {
	path := filepath.Join(t.TempDir(), "store.db")
	ctx := context.Background()
	db, container, err := openStore(ctx, path, storeTestKey)
	if err != nil {
		t.Fatalf("openStore: %v", err)
	}

	keys, err := libsignalgo.GenerateIdentityKeyPair()
	if err != nil {
		t.Fatal(err)
	}
	aci := uuid.New()
	data := &store.DeviceData{
		ACI:                aci,
		ACIIdentityKeyPair: keys,
		DeviceID:           2,
		EphemeralBackupKey: libsignalgo.BytesToBackupKey(bytes.Repeat([]byte{1}, backupKeyLength)),
		MediaRootBackupKey: libsignalgo.BytesToBackupKey(bytes.Repeat([]byte{2}, backupKeyLength)),
	}
	if err := container.PutDevice(ctx, data); err != nil {
		t.Fatalf("PutDevice: %v", err)
	}
	device, err := container.DeviceByACI(ctx, aci)
	if err != nil || device == nil {
		t.Fatalf("DeviceByACI = (%v, %v)", device, err)
	}

	hash := sha256.Sum256([]byte("control"))
	if err := device.EventBuffer.PutBufferedEvent(ctx, hash, []byte(controlPlaintext), 1); err != nil {
		t.Fatalf("control put: %v", err)
	}
	if n := eventBufferRows(t, db); n != 1 {
		t.Fatalf("control: the library's own buffer left %d rows, want 1 (the check below would prove nothing)", n)
	}
	var stored []byte
	if err := db.QueryRow("SELECT plaintext FROM signalmeow_event_buffer").Scan(&stored); err != nil || string(stored) != controlPlaintext {
		t.Fatalf("control: stored plaintext (%q, %v)", stored, err)
	}
	if _, err := db.Exec("DELETE FROM signalmeow_event_buffer"); err != nil {
		t.Fatal(err)
	}

	buffer := newEventBuffer()
	device.EventBuffer = buffer
	canaryHash := sha256.Sum256([]byte("canary"))
	if err := device.EventBuffer.PutBufferedEvent(ctx, canaryHash, []byte(canaryPlaintext), 2); err != nil {
		t.Fatal(err)
	}
	got, err := device.EventBuffer.GetBufferedEvent(ctx, canaryHash)
	if err != nil || got == nil || string(got.Plaintext) != canaryPlaintext {
		t.Fatalf("the in-memory buffer lost the canary: (%+v, %v)", got, err)
	}
	if err := device.EventBuffer.ClearBufferedEventPlaintext(ctx, canaryHash); err != nil {
		t.Fatal(err)
	}

	if n := eventBufferRows(t, db); n != 0 {
		t.Fatalf("the in-memory buffer wrote %d rows to signalmeow_event_buffer", n)
	}
	var plaintext []byte
	err = db.QueryRow("SELECT plaintext FROM signalmeow_event_buffer").Scan(&plaintext)
	if !errors.Is(err, sql.ErrNoRows) {
		t.Fatalf("plaintext query = %v, want sql.ErrNoRows", err)
	}
	if err := db.Close(); err != nil {
		t.Fatal(err)
	}

	for _, suffix := range storeFileSuffixes {
		content, err := os.ReadFile(path + suffix)
		if errors.Is(err, os.ErrNotExist) {
			continue
		}
		if err != nil {
			t.Fatal(err)
		}
		if bytes.Contains(content, []byte(canaryPlaintext)) {
			t.Fatalf("the canary is in %s", path+suffix)
		}
	}

	reopened, _, err := openStore(ctx, path, storeTestKey)
	if err != nil {
		t.Fatalf("reopen: %v", err)
	}
	defer reopened.Close()
	if n := eventBufferRows(t, reopened); n != 0 {
		t.Fatalf("after reopening the table holds %d rows", n)
	}
}
