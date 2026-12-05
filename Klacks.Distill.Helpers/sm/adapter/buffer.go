// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Adapter between the in-memory event buffer and the library's store.EventBuffer interface (design D16 P1, plan E2): nothing of
// a decrypted event is written to the store. Parameters: b is the in-memory buffer that holds the pending and processed events.
package adapter

import (
	"context"
	"time"

	"go.mau.fi/mautrix-signal/pkg/signalmeow/store"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/sm/membuffer"
)

var _ store.EventBuffer = (*eventBuffer)(nil)

type eventBuffer struct {
	b *membuffer.Buffer
}

// newEventBuffer returns an empty in-memory event buffer bounded by membuffer.MaxEntries.
func newEventBuffer() *eventBuffer {
	return &eventBuffer{b: membuffer.New(membuffer.MaxEntries, time.Now)}
}

// GetBufferedEvent returns nil, nil for an unknown hash, which is what the library's SQL store returns for sql.ErrNoRows and
// what bufferedDecryptTxn reads as "not buffered yet". A known event with a nil Plaintext is a processed one.
func (e *eventBuffer) GetBufferedEvent(_ context.Context, ciphertextHash [32]byte) (*store.BufferedEvent, error) {
	event, ok := e.b.Get(ciphertextHash)
	if !ok {
		return nil, nil
	}
	return &store.BufferedEvent{
		Plaintext:       event.Plaintext,
		ServerTimestamp: event.ServerTimestamp,
		InsertTimestamp: event.Inserted.UnixMilli(),
	}, nil
}

func (e *eventBuffer) PutBufferedEvent(_ context.Context, ciphertextHash [32]byte, plaintext []byte, serverTimestamp uint64) error {
	e.b.Put(ciphertextHash, plaintext, serverTimestamp)
	return nil
}

func (e *eventBuffer) ClearBufferedEventPlaintext(_ context.Context, ciphertextHash [32]byte) error {
	e.b.Clear(ciphertextHash)
	return nil
}

func (e *eventBuffer) DeleteBufferedEventsOlderThan(_ context.Context, maxTS time.Time) error {
	e.b.DeleteOlderThan(maxTS)
	return nil
}
